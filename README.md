# ARPYNET Inventory Collector

Open-source Windows x64 inventory collector, version 1.0.4 (QA).

Runs interactively as the current Windows user. Reads hardware, BIOS/UUID, baseboard, operating system, RAM, storage, battery and passive security status through Windows WMI and documented APIs. The complete mode also reads an explicit allowlist of installed corporate software names and versions. It does not collect remote-assistance application IDs, launch other applications, install a service, request elevated privileges, change Windows settings, or transmit the inventory automatically.

The computer's joined domain is obtained through WMI. The current interactive account is obtained through Windows Terminal Services APIs. If applicable and reachable, a read-only query to the current account's domain controller retrieves its full name for inventory assignment. No password, group memberships, SID, account enumeration or directory modifications are collected or performed. If the directory is inaccessible, the collector retains the observed Windows account and leaves unavailable fields empty.

The user reviews the inventory and explicitly saves a local JSON file (schema 5). Importing it into another system is a manual user action. This repository contains only the collector, not TICKETZ, its backend, any customer data, certificates or credentials.

## Build on GitHub

The [Build and signing workflow](.github/workflows/build.yml) builds the Windows executable on GitHub-hosted runners. Unsigned QA artifacts are not a production release. A trusted signed production artifact is not currently available.

## Code signing policy

[Code signing policy](CODE_SIGNING.md) — SignPath Foundation application pending.

## Privacy

[Privacy policy](PRIVACY.md). Only collect on devices where you have authorization.

## License

[MIT](LICENSE). The project uses nlohmann/json (MIT) and the MinGW-w64/GCC toolchain and runtime under their respective licenses. See [third-party notices](THIRD_PARTY.md). ARPYNET branding identifies the original project; the MIT license does not grant trademark rights.
