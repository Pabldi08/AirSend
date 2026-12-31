//! Process-wide shared PTP sockets (UDP 319/320) with per-peer dispatch.
//!
//! IEEE 1588 / gPTP uses fixed UDP ports 319 (event) and 320 (general).
//! Receivers (HomePods, nqptp-style implementations such as the ESP32
//! receiver) reject PTP packets whose source port is not 319/320, so every
//! PTP flow in the process has to send from these ports. Binding them once per
//! connection breaks as soon as two sessions are active at the same time: the
//! second bind fails and falls back to an ephemeral port, so the second peer
//! never receives PTP and its replies never reach the second flow.
//!
//! This module owns the two sockets once per process and routes incoming
//! packets to the registered peer sessions by source IP. Each flow registers
//! the peer IPs it cares about and gets its own packet queues; the sockets are
//! released when the last registration is dropped.

use airplay_core::error::{Error, Result};
use std::collections::HashMap;
use std::net::{IpAddr, SocketAddr};
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::{Arc, Mutex as StdMutex, OnceLock};
use std::time::Duration;
use tokio::net::UdpSocket;
use tokio::sync::{mpsc, watch};

use crate::ptp::{PTP_EVENT_PORT, PTP_GENERAL_PORT};

/// Maximum number of packets queued per registration and port.
const QUEUE_DEPTH: usize = 64;

/// Binding a just-released port can fail briefly while the previous shared
/// instance's receive loops finish dropping their sockets.
const BIND_RETRY_ATTEMPTS: usize = 5;
const BIND_RETRY_DELAY: Duration = Duration::from_millis(20);

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum PtpPortKind {
    Event,
    General,
}

impl PtpPortKind {
    fn label(self) -> &'static str {
        match self {
            Self::Event => "event",
            Self::General => "general",
        }
    }
}

/// A PTP datagram received on one of the shared sockets.
#[derive(Debug, Clone)]
pub struct PtpInbound {
    pub data: Vec<u8>,
    pub src: SocketAddr,
}

/// Per-registration receive queues for the shared PTP sockets.
pub struct PtpChannels {
    pub event_rx: mpsc::Receiver<PtpInbound>,
    pub general_rx: mpsc::Receiver<PtpInbound>,
}

struct PeerEntry {
    id: u64,
    event_tx: mpsc::Sender<PtpInbound>,
    general_tx: mpsc::Sender<PtpInbound>,
}

struct SharedPtp {
    event: Arc<UdpSocket>,
    general: Arc<UdpSocket>,
    peers: StdMutex<HashMap<IpAddr, Vec<PeerEntry>>>,
    shutdown: watch::Sender<bool>,
}

impl SharedPtp {
    fn dispatch(&self, kind: PtpPortKind, data: &[u8], src: SocketAddr) {
        let peers = self.peers.lock().unwrap_or_else(|e| e.into_inner());
        let Some(entries) = peers.get(&src.ip()) else {
            tracing::trace!(
                peer = %src.ip(),
                port = kind.label(),
                "PTP: dropping packet from unregistered peer"
            );
            return;
        };
        let packet = PtpInbound {
            data: data.to_vec(),
            src,
        };
        for entry in entries {
            let tx = match kind {
                PtpPortKind::Event => &entry.event_tx,
                PtpPortKind::General => &entry.general_tx,
            };
            match tx.try_send(packet.clone()) {
                Ok(()) => {}
                Err(mpsc::error::TrySendError::Full(_)) => {
                    tracing::debug!(
                        peer = %src.ip(),
                        port = kind.label(),
                        "PTP: dropped packet, session queue full"
                    );
                }
                Err(mpsc::error::TrySendError::Closed(_)) => {}
            }
        }
    }
}

/// Active shared instance, if any. Lock order is `ACTIVE` -> `SharedPtp::peers`.
static ACTIVE: StdMutex<Option<Arc<SharedPtp>>> = StdMutex::new(None);
static NEXT_ID: AtomicU64 = AtomicU64::new(1);

fn create_lock() -> &'static tokio::sync::Mutex<()> {
    static LOCK: OnceLock<tokio::sync::Mutex<()>> = OnceLock::new();
    LOCK.get_or_init(|| tokio::sync::Mutex::new(()))
}

async fn bind_port(port: u16, label: &str) -> Result<UdpSocket> {
    let mut last_err = None;
    for attempt in 0..BIND_RETRY_ATTEMPTS {
        match UdpSocket::bind(("0.0.0.0", port)).await {
            Ok(socket) => {
                tracing::info!("PTP: shared {} port {} ready", label, port);
                return Ok(socket);
            }
            Err(e) => {
                last_err = Some(e);
                if attempt + 1 < BIND_RETRY_ATTEMPTS {
                    tokio::time::sleep(BIND_RETRY_DELAY).await;
                }
            }
        }
    }
    let err = last_err.expect("bind loop runs at least once");
    if port == 0 {
        return Err(err.into());
    }
    let fallback = UdpSocket::bind("0.0.0.0:0").await?;
    tracing::warn!(
        "PTP: shared {} port {} unavailable ({}), using ephemeral port {}",
        label,
        port,
        err,
        fallback.local_addr()?.port()
    );
    Ok(fallback)
}

async fn create_shared() -> Result<Arc<SharedPtp>> {
    let event = bind_port(PTP_EVENT_PORT, "event").await?;
    let general = bind_port(PTP_GENERAL_PORT, "general").await?;
    let (shutdown_tx, shutdown_rx) = watch::channel(false);
    let shared = Arc::new(SharedPtp {
        event: Arc::new(event),
        general: Arc::new(general),
        peers: StdMutex::new(HashMap::new()),
        shutdown: shutdown_tx,
    });
    tokio::spawn(receive_loop(
        shared.clone(),
        PtpPortKind::Event,
        shutdown_rx.clone(),
    ));
    tokio::spawn(receive_loop(
        shared.clone(),
        PtpPortKind::General,
        shutdown_rx,
    ));
    Ok(shared)
}

async fn receive_loop(
    shared: Arc<SharedPtp>,
    kind: PtpPortKind,
    mut shutdown: watch::Receiver<bool>,
) {
    let socket = match kind {
        PtpPortKind::Event => shared.event.clone(),
        PtpPortKind::General => shared.general.clone(),
    };
    let mut buf = [0u8; 2048];
    loop {
        tokio::select! {
            changed = shutdown.changed() => {
                if changed.is_err() || *shutdown.borrow() {
                    break;
                }
            }
            result = socket.recv_from(&mut buf) => {
                match result {
                    Ok((len, src)) => shared.dispatch(kind, &buf[..len], src),
                    Err(e) => {
                        tracing::warn!("PTP: shared {} socket error: {}", kind.label(), e);
                        tokio::time::sleep(Duration::from_millis(10)).await;
                    }
                }
            }
        }
    }
    tracing::debug!("PTP: shared {} receive loop stopped", kind.label());
}

/// Registration of one PTP session with the shared sockets.
///
/// Keeps the shared sockets alive while the session runs and unregisters its
/// peer IPs on drop. The shared sockets are closed once the last registration
/// is dropped.
pub struct PtpRegistration {
    shared: Arc<SharedPtp>,
    id: u64,
    peers: Vec<IpAddr>,
}

impl PtpRegistration {
    /// Register a session for the given peer IPs.
    ///
    /// Packets received from any of `peers` are queued on the returned
    /// channels; packets from other IPs are dropped by the dispatcher.
    pub async fn open(peers: &[IpAddr]) -> Result<(Self, PtpChannels)> {
        let _create = create_lock().lock().await;
        let (event_tx, event_rx) = mpsc::channel(QUEUE_DEPTH);
        let (general_tx, general_rx) = mpsc::channel(QUEUE_DEPTH);
        let id = NEXT_ID.fetch_add(1, Ordering::Relaxed);

        let shared = loop {
            // Attach to the active instance and register our senders while
            // holding ACTIVE, so a concurrent last-drop cannot tear it down
            // between lookup and registration.
            let existing = {
                let global = ACTIVE.lock().unwrap_or_else(|e| e.into_inner());
                if let Some(shared) = global.as_ref() {
                    let mut table = shared.peers.lock().unwrap_or_else(|e| e.into_inner());
                    for &ip in peers {
                        table.entry(ip).or_default().push(PeerEntry {
                            id,
                            event_tx: event_tx.clone(),
                            general_tx: general_tx.clone(),
                        });
                    }
                    Some(shared.clone())
                } else {
                    None
                }
            };
            if let Some(shared) = existing {
                break shared;
            }

            let created = create_shared().await?;
            let mut global = ACTIVE.lock().unwrap_or_else(|e| e.into_inner());
            if global.is_none() {
                *global = Some(created.clone());
                let mut table = created.peers.lock().unwrap_or_else(|e| e.into_inner());
                for &ip in peers {
                    table.entry(ip).or_default().push(PeerEntry {
                        id,
                        event_tx: event_tx.clone(),
                        general_tx: general_tx.clone(),
                    });
                }
                drop(table);
                break created;
            }
            // Another instance was installed while we were binding; discard
            // ours and attach to the active one on the next iteration.
            drop(global);
            let _ = created.shutdown.send(true);
        };

        Ok((
            Self {
                shared,
                id,
                peers: peers.to_vec(),
            },
            PtpChannels {
                event_rx,
                general_rx,
            },
        ))
    }

    /// Shared PTP event socket (source port 319 when available).
    pub fn event_socket(&self) -> &Arc<UdpSocket> {
        &self.shared.event
    }

    /// Shared PTP general socket (source port 320 when available).
    pub fn general_socket(&self) -> &Arc<UdpSocket> {
        &self.shared.general
    }
}

impl Drop for PtpRegistration {
    fn drop(&mut self) {
        let mut global = ACTIVE.lock().unwrap_or_else(|e| e.into_inner());
        let mut table = self.shared.peers.lock().unwrap_or_else(|e| e.into_inner());
        for ip in &self.peers {
            if let Some(entries) = table.get_mut(ip) {
                entries.retain(|entry| entry.id != self.id);
                if entries.is_empty() {
                    table.remove(ip);
                }
            }
        }
        if table.is_empty() {
            if let Some(current) = global.as_ref() {
                if Arc::ptr_eq(current, &self.shared) {
                    *global = None;
                    let _ = self.shared.shutdown.send(true);
                }
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::net::Ipv4Addr;

    fn local_target(socket: &UdpSocket) -> SocketAddr {
        let addr = socket.local_addr().unwrap();
        if addr.ip().is_unspecified() {
            SocketAddr::new(IpAddr::V4(Ipv4Addr::LOCALHOST), addr.port())
        } else {
            addr
        }
    }

    /// The dispatcher is process-global and its receive loops live on the
    /// runtime that created it, so tests must not run concurrently.
    async fn serial() -> tokio::sync::MutexGuard<'static, ()> {
        static LOCK: OnceLock<tokio::sync::Mutex<()>> = OnceLock::new();
        LOCK.get_or_init(|| tokio::sync::Mutex::new(()))
            .lock()
            .await
    }

    async fn wait_for_idle() {
        for _ in 0..50 {
            if ACTIVE
                .lock()
                .unwrap_or_else(|e| e.into_inner())
                .is_none()
            {
                // Give the receive loops a moment to drop the sockets.
                tokio::time::sleep(Duration::from_millis(20)).await;
                return;
            }
            tokio::time::sleep(Duration::from_millis(10)).await;
        }
        panic!("shared PTP dispatcher did not shut down");
    }

    #[tokio::test]
    async fn concurrent_registrations_share_the_same_sockets() {
        let _serial = serial().await;
        let peer_a = IpAddr::V4(Ipv4Addr::LOCALHOST);
        let (reg_a, _channels_a) = PtpRegistration::open(&[peer_a]).await.unwrap();
        let (reg_b, _channels_b) = PtpRegistration::open(&[peer_a]).await.unwrap();

        assert_eq!(
            local_target(reg_a.event_socket()),
            local_target(reg_b.event_socket()),
            "second session must reuse the shared event socket"
        );
        assert_eq!(
            local_target(reg_a.general_socket()),
            local_target(reg_b.general_socket()),
            "second session must reuse the shared general socket"
        );
        drop(reg_a);
        drop(reg_b);
        wait_for_idle().await;
    }

    #[tokio::test]
    async fn packets_are_routed_by_source_ip() {
        let _serial = serial().await;
        let peer_a = IpAddr::V4(Ipv4Addr::LOCALHOST);
        let peer_b_ip = Ipv4Addr::new(127, 0, 0, 2);
        let Ok(sender_b) = UdpSocket::bind((peer_b_ip, 0)).await else {
            // Some platforms do not allow binding 127.0.0.2; skip there.
            return;
        };
        let peer_b = IpAddr::V4(peer_b_ip);

        let (reg_a, mut channels_a) = PtpRegistration::open(&[peer_a]).await.unwrap();
        let (reg_b, mut channels_b) = PtpRegistration::open(&[peer_b]).await.unwrap();
        let event_target = local_target(reg_a.event_socket());

        let sender_a = UdpSocket::bind((Ipv4Addr::LOCALHOST, 0)).await.unwrap();
        sender_a.send_to(b"from-a", event_target).await.unwrap();
        sender_b.send_to(b"from-b", event_target).await.unwrap();

        let packet_a = tokio::time::timeout(Duration::from_secs(2), channels_a.event_rx.recv())
            .await
            .expect("peer A packet timed out")
            .expect("channel closed");
        assert_eq!(packet_a.data, b"from-a");
        assert_eq!(packet_a.src.ip(), peer_a);

        let packet_b = tokio::time::timeout(Duration::from_secs(2), channels_b.event_rx.recv())
            .await
            .expect("peer B packet timed out")
            .expect("channel closed");
        assert_eq!(packet_b.data, b"from-b");
        assert_eq!(packet_b.src.ip(), peer_b);

        // Peer A's flow must not see peer B's traffic (and vice versa).
        assert!(channels_a.event_rx.try_recv().is_err());
        assert!(channels_b.event_rx.try_recv().is_err());
        drop(reg_a);
        drop(reg_b);
        wait_for_idle().await;
    }

    #[tokio::test]
    async fn sockets_are_released_after_the_last_registration() {
        let _serial = serial().await;
        let peer = IpAddr::V4(Ipv4Addr::LOCALHOST);
        for _ in 0..3 {
            let (registration, mut channels) = PtpRegistration::open(&[peer]).await.unwrap();
            let target = local_target(registration.event_socket());
            let sender = UdpSocket::bind((Ipv4Addr::LOCALHOST, 0)).await.unwrap();
            sender.send_to(b"ping", target).await.unwrap();
            let packet = tokio::time::timeout(Duration::from_secs(2), channels.event_rx.recv())
                .await
                .expect("packet timed out after re-creating the dispatcher")
                .expect("channel closed");
            assert_eq!(packet.data, b"ping");
            drop(registration);
            wait_for_idle().await;
        }

        // A fresh registration must succeed and still receive packets.
        let (registration, mut channels) = PtpRegistration::open(&[peer]).await.unwrap();
        let target = local_target(registration.event_socket());
        let sender = UdpSocket::bind((Ipv4Addr::LOCALHOST, 0)).await.unwrap();
        sender.send_to(b"again", target).await.unwrap();
        let packet = tokio::time::timeout(Duration::from_secs(2), channels.event_rx.recv())
            .await
            .expect("packet timed out after re-creating the dispatcher")
            .expect("channel closed");
        assert_eq!(packet.data, b"again");
        drop(registration);
        wait_for_idle().await;
    }
}
