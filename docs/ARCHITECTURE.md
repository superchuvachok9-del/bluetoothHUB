# Architecture

Bluetooth Hub is split into a Windows UI shell and a platform-independent domain core.

## Projects

- **BluetoothHub.App** — WinUI 3 desktop application, navigation, presentation, and Windows-specific composition root.
- **BluetoothHub.Core** — device models, capability states, and abstractions. This project must not depend on Windows UI APIs.

## Planned modules

- Discovery: enumerate paired, connected, and discoverable Windows devices.
- Battery providers: Windows device properties, BLE GATT Battery Service, and supported HID/vendor paths.
- Device profiles: capability metadata and provider selection.
- Monitoring: connection events, battery snapshots, and notifications.
- Persistence: SQLite history and user preferences.

## Data integrity

Every telemetry value must include availability state and, where possible, source and timestamp. Never infer a battery percentage from connection state or device model alone.

## Development sequence

1. UI and solution foundation.
2. Windows device enumeration.
3. Battery provider pipeline.
4. Device detail and capability views.
5. Monitoring and persistence.
6. Device actions and advanced modem providers.
