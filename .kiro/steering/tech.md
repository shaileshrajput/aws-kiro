# Technology Stack

## Runtime & Framework

- **Runtime**: .NET 10 (LTS)
- **SDK Version**: 10.0.100 (see `global.json`)
- **Language**: C# 13 with nullable reference types enabled
- **Web Framework**: ASP.NET Core MVC
- **Host**: Kestrel (in-process hosting model)

## Core Libraries

### Data Access & ORM
- **ORM**: linq2db 6.2.1 (lightweight, high-performance LINQ to database)
- **Migrations**: FluentMigrator 8.0.1 with custom naming conventions
- **Pattern**: Generic repository (`IRepository<T>`) with caching and bulk operation support
- **Database Drivers**:
  - SQL Server 2019+ (`Microsoft.Data.SqlClient`)
  - MySQL 5.7+ (`MySqlConnector`)
  - PostgreSQL 12+ (`Npgsql`)
  - SQLite (testing)

### Backend Services & Tools
- **Dependency Injection**: Autofac 10.0.0 + ASP.NET Core DI
- **Validation**: FluentValidation 12.1.1 (server & client-side)
- **Mapping**: Mapster 10.0.9 (object-to-object)
- **Serialization**: Newtonsoft.Json (AspNetCoreMvc.NewtonsoftJson)
- **Async Utilities**: Nito.AsyncEx.Coordination 5.1.2
- **Dynamic LINQ**: System.Linq.Dynamic.Core 1.6.7

### Caching & Performance
- **In-Process**: `MemoryCache`
- **Distributed**: Redis (`StackExchange.Redis 9.0.9`) or SQL Server distributed cache
- **Cache Manager**: `IStaticCacheManager` abstraction with multi-layer support

### Media & Documents
- **Images**: SkiaSharp 3.119.4 (image processing, vector graphics)
- **SVG**: Svg.Skia 3.0.6
- **PDF**: PdfRpt.Core 1.5.15
- **Excel**: ClosedXML 0.105.0
- **File Management**: elFinder.NetCore 1.6.0

### Messaging & Communication
- **Email**: MailKit 4.13.0 (SMTP client)
- **Compression**: WebMarkupMin.AspNetCoreLatest 2.20.0 (HTML minification)
- **Bundling**: LigerShark.WebOptimizer.Core 3.0.477 (CSS/JS optimization)

### Frontend Libraries
- **jQuery**: 3.7.1
- **Bootstrap**: 4.6.0
- **DataTables**: 2.1.8 (with Bootstrap 4 styling)
- **Charts**: Chart.js 4.5.0
- **Rich Text**: Summernote 0.9.1
- **Date/Time**: Moment.js 2.30.1, Globalize 1.7.0
- **File Upload**: FilePond 4.32.9
- **UI Theme**: AdminLTE 3.2.0
- **Task Runner**: Gulp 4.0.2 (for bundling/minification)
- **Icons**: Font Awesome Free 7.0.1

## External API Integrations

- **Payments**: PayPal Commerce REST API
- **Shipping**: UPS, FedEx APIs
- **Tax**: Avalara
- **AI**: OpenAI (ChatGPT), Google (Gemini), DeepSeek
- **Email**: Brevo (Sendinblue), Twilio SMS
- **Translation**: Google Cloud Translation V2, DeepL
- **CRM**: Microsoft Dynamics 365
- **Authentication**: Facebook OAuth, Google Authenticator (2FA)
- **Search**: Lucene.NET
- **GeoIP**: MaxMind.GeoIP2 5.3.0
- **Exchange Rates**: European Central Bank (ECB)
- **File Storage**: Azure Blob Storage (via plugin)

## Build System

### Build Tool: MSBuild (via dotnet CLI)

**Common Commands**:

```bash
# Restore NuGet packages
dotnet restore src

# Build solution (Debug)
dotnet build src

# Build for Release
dotnet build --configuration Release src

# Run all tests
dotnet test --configuration Release src

# Run specific test project
dotnet test src/Tests/Nop.Tests/Nop.Services.Tests/Nop.Services.Tests.csproj

# Publish web app
dotnet publish src/Presentation/Nop.Web/Nop.Web.csproj -c Release -o ./published

# Docker build
docker build -t nopcommerce .

# Docker compose (SQL Server + nopCommerce)
docker-compose up

# Clean build artifacts
dotnet clean src
```

### Project Structure

- **Build Configuration**: `src/Directory.Build.props` (target framework, implicit usings, nullable settings)
- **Solution**: `src/NopCommerce.sln`
- **Main Projects**:
  - `src/Libraries/Nop.Core/Nop.Core.csproj`
  - `src/Libraries/Nop.Data/Nop.Data.csproj`
  - `src/Libraries/Nop.Services/Nop.Services.csproj`
  - `src/Presentation/Nop.Web/Nop.Web.csproj`
  - `src/Presentation/Nop.Web.Framework/Nop.Web.Framework.csproj`

## Testing

- **Framework**: NUnit 4.5.1
- **Mocking**: Moq 4.20.72
- **Assertions**: AwesomeAssertions 9.4.0 (fluent)
- **Test Database**: SQLite in-memory
- **Base Test Class**: `BaseNopTest` (provides full DI container, sample data)
- **Naming**: `MethodName_Scenario_ExpectedResult` (AAA structure)
- **Coverage**: Minimum 80% line coverage for new/modified code

### Test Projects

- `src/Tests/Nop.Tests/Nop.Core.Tests/`
- `src/Tests/Nop.Tests/Nop.Data.Tests/`
- `src/Tests/Nop.Tests/Nop.Services.Tests/` (20+ suites)
- `src/Tests/Nop.Tests/Nop.Web.Tests/`

## CI/CD

- **Platform**: GitHub Actions
- **Pipeline**: `.github/workflows/dotnet.yml`
- **Triggers**: Develop branch commits, pull requests
- **Build Steps**: Checkout, Setup .NET 10, Restore, Build (Release), Test

## Development Environment

- **IDE**: Visual Studio 2022+ or VS Code
- **Required SDK**: .NET 10 SDK
- **Package Manager**: NuGet (via dotnet CLI)
- **Frontend Build**: Gulp tasks in `src/Presentation/Nop.Web/`

## Code Style & Standards

- **Language Features**: C# 13 nullable enabled
- **Async**: All I/O operations are async (`Task<T>`, `async/await`)
- **Naming**: PascalCase for public members, camelCase for locals
- **Repository Queries**: Use LINQ; no string concatenation (prevent SQL injection)
- **Validation**: Server-side FluentValidation; client-side unobtrusive validation
- **Security**: OWASP ASVS Level 2 target; no secrets in code
