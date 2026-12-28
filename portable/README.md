# ARPYNET Inventory Collector Portable 1.1.2
Windows Forms desktop application, .NET 10, Windows x64. Portable self-contained single executable; no installation, service, administrator elevation or automatic transmission.
The UI separates Summary, Hardware, Software (search), Licenses, Diagnostics, Peripherals and raw JSON. Quick capture uses core equipment identity; full mode adds program display metadata, masked Windows and Office licensing information if exposed, physical network adapter metadata, local monitor/printer metadata and KB updates. Full product keys and credentials are never collected. Microsoft 365 cloud subscription entitlement may not be exposed locally. Remote support products remain excluded.
Schema v6: extended.details is null in quick mode, otherwise bounded arrays with coverage flags. Program list is capped at 512 entries and 150 KB of serialized metadata, with explicit truncation. Max export 256 KiB. Previous schema v5 remains supported in TICKETZ. Signed production release and validation on authorized Windows hardware remain separate from QA.


1.0.8: No remote support software or identifiers are collected. Expanded read-only Windows hardware profile includes CPU clocks/cache, memory capacity, BIOS/SMBIOS, Windows product ID (not a key), graphics drivers, audio and battery metadata. Full license keys and secrets remain excluded.

1.0.9: Local adapter configuration (assigned IP/prefix, MAC, gateway, DNS, DHCP, MTU and link state) via Windows/.NET, no network scans, public IP lookup, Wi-Fi profiles or credentials. Adds selected hardware device/driver metadata, active monitor EDID identification and Windows release settings. No remote access software or secrets collected.

1.1.0: Read-only maintenance profile for local storage health/reliability, partitions, RAM modules, CPU, reported video memory, battery estimate, firewall status, TPM version, Defender signature metadata, reboot indicators, updates and peripheral status. Unsupported fields remain unavailable; no drive tests, network scans, secrets or remote-access features.
