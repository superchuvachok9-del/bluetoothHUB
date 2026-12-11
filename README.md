# Bluetooth Hub

Advanced wireless device management and monitoring for Windows 10/11.

Bluetooth Hub is a native Windows desktop application focused on discovering devices, reporting trustworthy battery information, and monitoring connection state.

## Project status

Early development. The repository is being scaffolded.

## Planned stack

- C# / .NET 10
- WinUI 3 / Windows App SDK
- MVVM and dependency injection
- SQLite for local history

## Principles

- Never fabricate device telemetry. Unsupported or unavailable values are shown explicitly.
- Keep Windows API access outside the UI layer.
- Treat device capabilities as optional and provider-specific.
- Test core logic independently from physical Bluetooth hardware.

## License

TBD.
