# Privacy policy

The program is an interactive local inventory tool. It reads only specified equipment fields and, when available, the current Windows account's domain and full name for asset assignment.

- No background agent, remote-control integration, credentials, passwords, user documents, browser history, domain group membership or enumeration of other users.
- Read-only WMI and current-session queries. A domain account lookup may use the organization's domain controller under the current Windows account's existing permissions; it does not send data to ARPYNET or other Internet services.
- The resulting information remains in memory until the operator manually saves a JSON file at a chosen location. The operator can inspect it before saving or choose not to save it.
- No automatic upload, telemetry, or external network service is used. Any subsequent manual import or transmission is at the operator's direction and subject to their organization's policies.
- Authorized personnel should handle the JSON as confidential inventory information.

Contact: soporte@arpynet.com.

Full capture includes installed-program display metadata (machine and current account only), observed Windows/Office activation state and last five characters when exposed, physical network adapter metadata, local monitors/printers and Windows KB identifiers. It never reads full product keys, activation tokens, passwords, uninstall commands or installation paths. Remote support products are excluded from the software inventory. No account enumeration, network discovery or automatic upload. The selected operator can review and omit the full capture by using quick mode.


1.0.8: No remote support software or identifiers are collected. Expanded read-only Windows hardware profile includes CPU clocks/cache, memory capacity, BIOS/SMBIOS, Windows product ID (not a key), graphics drivers, audio and battery metadata. Full license keys and secrets remain excluded.

1.0.9: Local adapter configuration (assigned IP/prefix, MAC, gateway, DNS, DHCP, MTU and link state) via Windows/.NET, no network scans, public IP lookup, Wi-Fi profiles or credentials. Adds selected hardware device/driver metadata, active monitor EDID identification and Windows release settings. No remote access software or secrets collected.

1.1.0: Read-only maintenance profile for local storage health/reliability, partitions, RAM modules, CPU, reported video memory, battery estimate, firewall status, TPM version, Defender signature metadata, reboot indicators, updates and peripheral status. Unsupported fields remain unavailable; no drive tests, network scans, secrets or remote-access features.
