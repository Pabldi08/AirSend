"""Announces made-up AirPlay speakers so the interface can be checked without hardware."""

import socket
import sys
import time

from zeroconf import IPVersion, ServiceInfo, Zeroconf

SPEAKERS = {
    "en": [("Living room", "AudioAccessory5,1"), ("Bedroom", "AudioAccessory5,1"), ("Kitchen", "Speaker1,1")],
    "es": [("Salón", "AudioAccessory5,1"), ("Dormitorio", "AudioAccessory5,1"), ("Cocina", "Speaker1,1")],
}


def service(index: int, name: str, model: str) -> ServiceInfo:
    kind = "_airplay._tcp.local."
    return ServiceInfo(
        kind,
        f"{name}.{kind}",
        addresses=[socket.inet_aton(f"192.168.1.{40 + index}")],
        port=7000,
        properties={
            "deviceid": f"02:00:00:00:00:{index:02X}",
            "model": model,
            "features": "0x4A7FCA00,0xBC356BD0",
            "srcvers": "770.8.1",
        },
        server=f"airsend-demo-{index}.local.",
    )


def main() -> None:
    zeroconf = Zeroconf(ip_version=IPVersion.V4Only)
    for index, (name, model) in enumerate(SPEAKERS[sys.argv[1]], 1):
        zeroconf.register_service(service(index, name, model))
    print("ready", flush=True)
    try:
        while True:
            time.sleep(1)
    finally:
        zeroconf.close()


if __name__ == "__main__":
    main()
