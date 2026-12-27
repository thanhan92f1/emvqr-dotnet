# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0] - 2026-12-27

### Added

- `EmvQrCode.Parse` / `TryParse`: CRC-16/CCITT-FALSE check, TLV parsing with
  nested templates, duplicate and length checks, validation of the
  well-known fields, typed accessors (amount, currency, merchant, bill
  number, purpose...).
- `EmvQrBuilder`: fluent builder that orders data objects and appends the
  CRC; `DataObject` primitives and templates.
- `VietQr`: create and parse Napas VietQR transfer codes (account or card,
  static or dynamic), `RemoveDiacritics` for transfer messages.
- `Crc16` helpers.
- Release workflow publishing the `.nupkg`, symbols package and SHA256SUMS
  to GitHub releases.

[Unreleased]: https://github.com/thanhan92f1/emvqr-dotnet/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/thanhan92f1/emvqr-dotnet/releases/tag/v0.1.0
