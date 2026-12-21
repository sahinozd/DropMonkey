# Security Policy

## Supported Scope

Security reports cover the current development version of Drop Monkey.

Relevant concerns include unsafe saved-data handling, dependency/native-library
vulnerabilities, and Android host behavior, the global scoreboard API that could expose users or data.

## Reporting a Vulnerability

**Do not disclose an unpatched vulnerability, exploit details or private data
in a public issue.**

If GitHub private vulnerability reporting is enabled, use
[Report a vulnerability](https://github.com/sahinozd/DropMonkey/security/advisories/new).
If that option is unavailable, contact the maintainer privately through a
contact method listed on the [GitHub profile](https://github.com/sahinozd).
Keep sensitive details out of public issues and discussions.

Include the affected build/platform, impact, reproduction steps and any
necessary sanitized logs. Never include passwords, signing keys or personal
save data. Give the maintainer time to investigate before public disclosure.

Ordinary gameplay bugs and feature requests belong in
[GitHub issues](https://github.com/sahinozd/DropMonkey/issues).

## Installation Safety

Use the isolated Android test package described in [README.md](README.md).
Keep development installs and saves separate from player installations.
