# Security policy

## Supported versions

Only the latest release receives security fixes.

## Reporting a vulnerability

Please report vulnerabilities privately through GitHub's
[private vulnerability reporting](https://github.com/thanhan92f1/emvqr-dotnet/security/advisories/new)
("Report a vulnerability" on the Security tab). Do not open a public issue.

QR payloads are untrusted input (anyone can print a sticker). Exceptions
other than `EmvQrFormatException` / `ArgumentException` from `Parse`,
crashes, hangs, payloads that validate but decode to different beneficiary
data than a bank app would show, and builder output with a wrong CRC are
all security issues.

Do not include real account numbers in reports.
