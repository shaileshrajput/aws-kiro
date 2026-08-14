---
inclusion: fileMatch
fileMatchPattern: "**/*.cs"
---
# C# Backend Standards
- Target <net8.0>; nullable enabled; treat warnings as errors
- All I/O async; CancellationToken threaded through every layer
- EF Core: no lazy loading; explicit Include; AsNoTracking for reads
- Records for DTOs; no anemic setters on domain entities
- MediatR handlers: one per use case, no business logic in controllers