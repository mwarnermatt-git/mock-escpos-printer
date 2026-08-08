# MockPrinter

A mock ESC/POS network receipt printer for Windows. Point your POS software at
it instead of a real thermal printer: it listens on TCP port 9100, renders the
receipt live — the paper physically rises out of the tray — and archives every
cut receipt to disk.

![MockPrinter rendering a receipt — the printer is entirely generated artwork](docs/screenshot.png)

## Why

Developing or testing POS integrations without burning thermal paper (or
needing the hardware at all). MockPrinter speaks enough ESC/POS for typical
receipts: styled text, alignment, reverse video, feeds, and cuts.

## Getting started

```bash
dotnet run
```

Or grab a built `MockPrinter.exe` and double-click it. The printer appears as
a floating window you can drag anywhere. Windows will ask for firewall
permission on first run — allow it if other devices on your network should be
able to print to it; printing from the same machine works either way.

Point any ESC/POS client at the IP and port shown on the tape label, or try it
from PowerShell:

```powershell
$c = [System.Net.Sockets.TcpClient]::new('127.0.0.1', 9100)
$s = $c.GetStream()
$bytes = [byte[]](0x1B,0x40) + [System.Text.Encoding]::ASCII.GetBytes("Hello, receipt!`n") + [byte[]](0x1D,0x56,0x00)
$s.Write($bytes, 0, $bytes.Length); $c.Close()
```

The cut command (`GS V`) plays the blade sound, tears the receipt off with the
slide animation, and saves a `.txt` copy into `Receipts/` beside the exe.

## Building a standalone copy

To hand someone a copy that runs without installing the .NET runtime, publish a
self-contained build:

```powershell
.\publish.ps1
```

This drops a single-file `MockPrinter.exe` (plus its `Assets\` folder) into
`publish\win-x64\`. Pass `-Runtime win-arm64` for ARM devices, or
`-SingleFile:$false` to leave the runtime as loose DLLs beside the exe.

## The controls

The whole front panel is live — every control is clickable right where you would
expect it on a real unit.

![The MP-9100 at rest](docs/at-rest.png)

| Control | Action |
| --- | --- |
| Power rocker (bottom right) | Close the app |
| **FEED** button | Tear off and clear the paper |
| **SAVE PDF** button | Export the current paper to a PDF |
| Tape label boxes | Printer name (cosmetic), listening port, this machine's IP |

<table>
<tr>
<td width="50%"><img src="docs/controls.png" alt="Status LEDs, SAVE PDF and FEED buttons" width="200"></td>
<td width="50%"><img src="docs/tape-label.png" alt="Tape label with printer name, port and IP" width="260"></td>
</tr>
<tr>
<td>Status LEDs and the SAVE&nbsp;PDF / FEED buttons.</td>
<td>Name and port are set right on the tape label; the IP updates itself.</td>
</tr>
</table>

Change the port by typing a new one on the tape label and pressing Enter — the
server restarts on the new port immediately.

## Command-line options

| Option | Effect |
| --- | --- |
| `--printerName <name>` | Label shown in the name box on the tape |
| `--printerPort <port>` | Listening port (default 9100) |

Example: `MockPrinter.exe --printerName "Dine In" --printerPort 9101`

## Supported ESC/POS commands

Text is decoded as code page 437. Unknown commands are consumed silently
rather than printed, and commands split across network packets are handled.

| Command | Bytes | Behavior |
| --- | --- | --- |
| Initialize | `ESC @` | Reset styles and alignment |
| Master style | `ESC ! n` | Bold `0x08`, double height `0x10`, double width `0x20`, italic `0x40`, underline `0x80` |
| Emphasize | `ESC E n` | Rendered double-size (project-specific, not bold) |
| Double height | `ESC 0x10 n` | Toggle double height (nonstandard, kept for legacy clients) |
| Alignment | `ESC a n` | 0 left, 1 center, 2 right |
| Print color | `ESC r n` | 0 black, 1 red |
| Feed lines | `ESC d n` | n line feeds |
| Feed units | `ESC J n` | Rendered as one line feed |
| Reverse video | `GS B n` | White-on-black printing |
| Character size | `GS ! n` | Width/height multipliers (rendered as double flags) |
| Paper cut | `GS V m [n]` | Cut marker, receipt saved, paper re-feeds; accepts 0/1/48/49 and function A/B forms |
| Accepted, ignored | `ESC t/R/=`, `GS a`, `DLE EOT/ENQ` | No side effects; there is no status back-channel |

## Receipts and PDFs

Every cut appends the paper's contents to a timestamped `.txt` in `Receipts/`
(falling back to `%LOCALAPPDATA%\MockPrinter\Receipts` if the install folder
is read-only). The SAVE PDF button exports whatever is currently on the paper
via [PDFsharp](https://www.pdfsharp.net/) (MIT).

## The artwork

The printer, tape label, and app icon are original vector art, generated —
not photographed. Sources live in [`assets-src/`](assets-src/); regenerate the
PNGs and the icon with:

```bash
powershell -ExecutionPolicy Bypass -File assets-src\generate.ps1
```

The script rasterizes the SVGs with headless Microsoft Edge, recovers the
alpha channel by rendering over black and white and un-compositing the pair,
and verifies the art contains no pure-black pixels (the window keys pure black
as transparent — that is how the app gets its printer-shaped window).

## License

[MIT](LICENSE)
