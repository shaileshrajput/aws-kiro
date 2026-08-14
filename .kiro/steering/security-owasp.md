# Security Standards (OWASP)

Target: OWASP ASVS Level 2. Review every change against OWASP Top 10 (2021)
and OWASP API Security Top 10 (2023).

## Hard rules
- No string-concatenated SQL. Parameterized queries or EF Core LINQ only. (A03)
- All input validated at the API boundary with an explicit allow-list schema. (A03)
- Authorization checked per resource, not just per endpoint — no IDOR/BOLA. (API1)
- No secrets in code, config files, or logs. Read from the configured secret store. (A05)
- Deserialization only into concrete known types. No polymorphic/binary deserialization. (A08)
- File uploads: validate extension AND content type AND magic bytes; store outside
  the web root; never execute; scan before processing.
- Outbound URLs from user input must be allow-listed (SSRF). (A10)
- Security headers on all responses: HSTS, X-Content-Type-Options, CSP, X-Frame-Options.

## When reviewing
Report findings as: severity, CWE ID, file:line, evidence, remediation options.
Do not silently "fix" security issues — propose the change and wait for approval.