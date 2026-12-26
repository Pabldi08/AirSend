# Publicar AirSend en Microsoft Store

Guía para enviar la primera versión. Los textos están listos para copiar y pegar.

La certificación tarda **hasta 3 días laborables**. Puedes enviar la solicitud hoy, pero la app no estará publicada hoy.

## 1. Crear la cuenta de desarrollador (gratis)

1. Entra en <https://storedeveloper.microsoft.com> y pulsa **Get started for free**. Empieza siempre desde esa dirección: otras entradas llevan al registro antiguo, que era de pago.
2. Elige **Individual developer** e inicia sesión con una cuenta personal de Microsoft.
3. Verifica tu identidad con un documento oficial y un selfie desde el móvil.
4. Completa tu perfil. El nombre de editor es el que verá todo el mundo en la Store.
5. Pulsa **Go to Partner Center dashboard**. Si no aparece **Apps & Games**, espera unos 5 minutos y abre <https://aka.ms/submitwindowsapp>.

La cuenta individual es para quien publica sin relación con un negocio o profesión, y no se puede convertir después en cuenta de empresa. Ayuda con el registro: storesupport@service.microsoft.com.

## 2. Reservar el nombre

1. En Partner Center, pulsa **New product** y elige **MSIX or PWA app**.
2. Escribe `AirSend`, pulsa **Check availability** y después **Reserve product name**. La reserva dura 3 meses.

Ya existe otro producto llamado AirSend, una plataforma de colaboración de CodeLathe/FileCloud. Si el nombre no está libre, o prefieres evitar una reclamación, reserva otro, por ejemplo `AirSend Audio`, y úsalo en el paso 3.

## 3. Crear el paquete con tu identidad

1. En Partner Center, abre **Product management > Product identity** y copia estos tres valores. Distinguen mayúsculas y minúsculas:
   - `Package/Identity/Name`
   - `Package/Identity/Publisher` (empieza por `CN=`)
   - `Package/Properties/PublisherDisplayName`
2. Abre [Native Windows en GitHub Actions](https://github.com/Pabldi08/AirSend/actions/workflows/native-windows.yml) y pulsa **Run workflow**.
3. Pega los tres valores. Rellena **Reserved app name** solo si el nombre no es `AirSend`.
4. Cuando termine, abre la ejecución y descarga **AirSend-Store-upload-to-Partner-Center**. Descomprime el zip: dentro está el archivo `.msix`.

Si descargas `AirSend-Store-test-build-do-not-upload`, es que la ejecución no llevaba los tres valores. La Store rechaza ese paquete.

El paquete no está firmado, y es correcto: lo firma Microsoft al certificarlo.

## 4. Probar antes de enviar

GitHub Actions instala el paquete, lo abre y lo desinstala, pero no tiene un altavoz AirPlay. Prueba con tu HomePod:

- Conectar, enviar audio, cambiar el volumen y parar.
- Cerrar la ventana y manejar el altavoz desde el icono de bandeja.
- Capturar una sola aplicación en Windows 11.
- Silenciar la salida local y comprobar que el sonido vuelve al parar.
- Reproducir durante al menos 30 minutos.

Graba un vídeo de uno o dos minutos con el HomePod sonando. Súbelo como oculto a YouTube o similar, porque quien revise la app quizá no tenga un altavoz compatible.

## 5. Rellenar la solicitud

En la página del producto, pulsa **Start submission**.

### Pricing and availability

- **Markets:** todos.
- **Audience:** Public audience.
- **Discoverability:** visible en la Store.
- **Base price:** Free.

### Properties

- **Category:** Music. No tiene subcategoría.
- **¿Accede, recopila o transmite información personal?:** Yes. AirSend transmite audio y guarda la dirección de los altavoces en el PC.
- **Privacy policy URL:** `https://github.com/Pabldi08/AirSend/blob/main/PRIVACY.md`
- **Website:** `https://github.com/Pabldi08/AirSend`
- **Support contact info:** `https://github.com/Pabldi08/AirSend/issues`
- **System requirements:** opcional, puedes dejarlo vacío. El altavoz se indica en la ficha.

### Age ratings

Elige la categoría de utilidad y contesta con sinceridad. AirSend no tiene violencia, sexo, lenguaje ofensivo, drogas, apuestas, compras, publicidad, chat ni contenido creado por usuarios. No comparte la ubicación y no da acceso libre a internet.

### Packages

Sube el `.msix` del paso 3. Comprueba que queda marcada la familia **Windows 10/11 Desktop**.

### Store listings

Los textos están [más abajo](#textos-de-la-ficha). Añade los idiomas **English (United States)** y **Spanish (Spain)**.

### Submission options

- **Publishing hold options:** si quieres elegir el momento del lanzamiento, marca **Don't publish this submission until I select Publish now**.
- **Notes for certification** y **Restricted capabilities:** los textos están [más abajo](#textos-para-la-revisión).

Pulsa **Submit for certification**.

## 6. Después de enviar

- El estado se ve en Partner Center. Si falla, el informe explica el motivo: corrígelo y envía una solicitud nueva.
- Tras aprobarse, la ficha aparece en unos 15 minutos.
- Para cada actualización, sube la versión en `Cargo.toml`, `Cargo.lock`, `native/AirSend.csproj` y `src-tauri/tauri.conf.json`, repite el paso 3 y crea una solicitud nueva. El primer número de versión no puede ser 0.

## Textos de la ficha

### English (United States)

**Short description**

```text
Send your PC audio to a HomePod or another AirPlay-compatible speaker on your network.
```

**Description**

```text
AirSend needs a HomePod or another AirPlay-compatible speaker on the same local network as your PC. It is made for HomePod. Other AirPlay speakers may work, but not all of them have been tested.

Play what you hear on your PC through your speaker. Choose a speaker, select "Send PC audio" and keep using your usual apps.

• Send all system audio or, on Windows 11, only the app you choose.
• Find speakers on your network automatically, or add one by its IP address.
• Play on a stereo pair or on two compatible HomePods in sync.
• Control speakers, volume and playback from the notification area.
• Mute your PC while the speaker keeps playing, on compatible audio devices.
• Choose a delay from 100 to 3000 ms to balance response time and stability.
• Release the speaker after a period of silence so other devices can use it.

Wireless playback adds a delay. AirSend suits music, podcasts and radio better than games or video, where the delay is noticeable.

AirSend is free, has no ads or accounts, and does not collect analytics. Audio goes straight from your PC to your speaker. Its source code is public under the GPL-3.0 license.

AirSend is an independent project and is not affiliated with Apple Inc. AirPlay and HomePod are trademarks of Apple Inc.
```

**Product features** (una por casilla)

```text
Send all system audio or a single app (Windows 11)
Automatic speaker discovery on your local network
Synchronized playback on stereo pairs and two compatible HomePods
Speakers, volume and playback from the notification area
Adjustable delay from 100 to 3000 ms
Mute PC output while the speaker keeps playing
Light and dark themes, in English and Spanish
```

**Search terms** (uno por casilla)

```text
wireless speaker
send audio
stream PC audio
audio streaming
Wi-Fi speaker
cast audio
system audio
```

### Spanish (Spain)

**Short description**

```text
Envía el audio de tu PC a un HomePod o a otro altavoz compatible con AirPlay de tu red.
```

**Description**

```text
AirSend necesita un HomePod u otro altavoz compatible con AirPlay en la misma red local que tu PC. Está pensado para HomePod. Otros altavoces AirPlay pueden funcionar, pero no se han probado todos.

Escucha en tu altavoz lo que suena en tu PC. Elige un altavoz, pulsa «Enviar audio del PC» y sigue usando tus aplicaciones de siempre.

• Envía todo el audio del sistema o, en Windows 11, solo la aplicación que elijas.
• Encuentra los altavoces de tu red automáticamente, o añade uno por su dirección IP.
• Reproduce en una pareja estéreo o en dos HomePod compatibles de forma sincronizada.
• Controla los altavoces, el volumen y la reproducción desde el área de notificación.
• Silencia el PC mientras el altavoz sigue sonando, en dispositivos de audio compatibles.
• Elige un retraso de 100 a 3000 ms para equilibrar rapidez y estabilidad.
• Libera el altavoz tras un periodo de silencio para que otros dispositivos puedan usarlo.

La reproducción inalámbrica añade un retraso. AirSend va mejor con música, pódcasts y radio que con juegos o vídeo, donde el retraso se nota.

AirSend es gratis, no tiene anuncios ni cuentas y no recopila analítica. El audio va directamente de tu PC a tu altavoz. Su código fuente es público, con licencia GPL-3.0.

AirSend es un proyecto independiente, sin relación con Apple Inc. AirPlay y HomePod son marcas de Apple Inc.
```

**Product features** (una por casilla)

```text
Envía todo el audio del sistema o una sola aplicación (Windows 11)
Detección automática de altavoces en tu red local
Reproducción sincronizada en parejas estéreo y en dos HomePod compatibles
Altavoces, volumen y reproducción desde el área de notificación
Retraso ajustable de 100 a 3000 ms
Silencia el PC mientras el altavoz sigue sonando
Temas claro y oscuro, en español e inglés
```

**Search terms** (uno por casilla)

```text
altavoz inalámbrico
enviar audio
audio del PC
transmitir audio
altavoz wifi
audio del sistema
sonido inalámbrico
```

### Comunes a los dos idiomas

- **What's new in this version:** vacío en el primer envío.
- **Screenshots:** en **AirSend-Store-screenshots**, de la misma ejecución de GitHub Actions, hay capturas en inglés (`en-`) y español (`es-`) con altavoces de ejemplo. Una captura tuya con el HomePod sonando es mejor primera imagen. Deben ser PNG de 1366×768 como mínimo.
- **Store logos, 1:1 app tile icon:** el icono original de AirSend a 300×300. El repositorio solo lo tiene a 32×32. Con el original en grande, `python tools/icon/store_sizes.py original.png` regenera también los tamaños del paquete.
- **Additional system requirements**, en **Minimum hardware**. En inglés y en español:

  ```text
  HomePod or another AirPlay-compatible speaker on the same local network
  ```

  ```text
  HomePod u otro altavoz compatible con AirPlay en la misma red local
  ```

- **Copyright and trademark info:**

  ```text
  AirPlay and HomePod are trademarks of Apple Inc., registered in the U.S. and other countries and regions.
  ```

- **Additional license terms:**

  ```text
  AirSend is free software under the GNU General Public License, version 3 or later (GPL-3.0-or-later). That license applies to your use of the app instead of the Standard Application License Terms. License and source code: https://github.com/Pabldi08/AirSend
  ```

## Textos para la revisión

### Notes for certification

Pon el enlace de tu vídeo antes de pegarlo.

```text
AirSend sends Windows audio to AirPlay-compatible speakers on the local network. Playing sound needs a HomePod or another AirPlay-compatible speaker on the same network. This requirement is at the start of the description.

Video of the app with a real speaker: PASTE THE LINK HERE

What can be tested without a speaker:
1. Open AirSend. No account is needed. After a few seconds the Speakers page explains that no speaker was found and what to check.
2. Open Audio to choose the audio source and the playback delay, and Diagnostics to export a report.
3. Open Settings (bottom left) to change the theme or language and to read the privacy policy.
4. Close the window. AirSend keeps running in the notification area. Right-click its icon for the menu. Quit closes the app completely.

With a speaker: select Connect next to it, play audio in any app and select "Send PC audio".
```

### Restricted capabilities: runFullTrust

```text
AirSend is a desktop app built with WinUI 3 and a native audio engine, so it runs as a full trust process. It uses desktop APIs for its main function:
- WASAPI loopback capture, for the whole system or for one process, to read the audio the user chooses to send.
- Endpoint and session volume control, to mute the PC while the speaker plays and to restore it afterwards.
- MMCSS thread priorities, to deliver audio on time.
- Local network sockets, including UDP ports 319 and 320, for the clock that keeps speakers in sync.
- A notification area icon, so playback can continue with the window closed.

The package also declares one inbound UDP firewall rule, limited to AirSend.exe, because speakers send clock and resend messages to ports chosen for each session.

AirSend does not ask for administrator rights and does not install services or drivers. Its source code is public: https://github.com/Pabldi08/AirSend
```

## Enlaces oficiales

- [Registro de desarrollador](https://storedeveloper.microsoft.com)
- [Partner Center](https://aka.ms/submitwindowsapp)
- [Crear una solicitud MSIX](https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/create-app-submission)
- [Políticas de Microsoft Store](https://learn.microsoft.com/windows/apps/publish/store-policies)
- [Proceso de certificación](https://learn.microsoft.com/windows/apps/publish/publish-your-app/msix/app-certification-process)
- [Soporte para desarrolladores](https://aka.ms/windowsdevelopersupport)
