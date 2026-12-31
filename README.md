# Aurora

> **This project has moved.** Current work is in [Sktler/aurora-web](https://github.com/Sktler/aurora-web). Agents: read its [AGENTS.md](https://github.com/Sktler/aurora-web/blob/main/AGENTS.md) first. This Windows app is kept for historical reference.

Aurora is a Windows desktop AI companion application built with C# and WPF.

## Project tracking

Use [GitHub issues](https://github.com/Sktler/Aurora-os/issues) for requirements, decisions, and verification. The [Aurora project board](https://github.com/users/Sktler/projects/2) tracks priorities and progress.

## Security and recovery

Aurora includes profile recovery and protected recovery-code storage:

- Profile recovery-code generation and protected verifier storage
- Recovery-code verification using PBKDF2-SHA256 with 600,000 iterations
- Encrypted recovery snapshots using AES-256-GCM
- Detached RSA-SHA256 signature verification
- Constant-time verification for sensitive recovery and pairing values

Recovery codes are not stored in plaintext by Aurora. Users are responsible for keeping their generated recovery code in a secure offline location.

## Windows ↔ Android connector

Aurora also contains the foundation for a secure Windows ↔ Android connector:

- Signed device-pairing requests using ECDSA P-256
- ECDH-based session-key derivation
- AES-256-GCM encrypted connector envelopes
- Sequence and replay protection
- Trusted-device storage and revocation
- Local UDP discovery metadata
- Capability and device fingerprint exchange
- A documented shared protocol for future Android implementation

Discovery is treated as untrusted metadata; a device must be authenticated and trusted before protected communication is established.

## Project

- **Platform:** Windows
- **UI:** WPF
- **Language:** C#
- **Target:** .NET 11
- **Repository:** `Sktler/Aurora-os`

For agent instructions and the code map, start with [AGENTS.md](AGENTS.md).
