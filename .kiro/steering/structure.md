# Project Structure

## Overview

nopCommerce follows a **three-tier layered architecture** with plugin-based extensibility. The codebase is organized into libraries (core, data, services), presentation layer (web), and plugins (32+ optional extensions).

## Directory Layout

```
nopCommerce/
├── .github/
│   └── workflows/
│       └── dotnet.yml              # CI/CD pipeline (GitHub Actions)
├── .kiro/                          # Kiro agent configuration & steering
├── src/
│   ├── Libraries/                  # Core libraries (dependency layers)
│   │   ├── Nop.Core/               # Foundation: base entities, caching, events
│   │   ├── Nop.Data/               # Data access: repositories, migrations
│   │   └── Nop.Services/           # Business logic: 30+ service namespaces
│   ├── Presentation/               # Web application & framework
│   │   ├── Nop.Web/                # MVC app: controllers, views, themes, plugins
│   │   └── Nop.Web.Framework/      # Shared: tag helpers, model factories, base classes
│   ├── Plugins/                    # Optional plugin packages (32+)
│   │   ├── Nop.Plugin.Payments.*/  # Payment integrations (PayPal, Manual, CheckMoneyOrder)
│   │   ├── Nop.Plugin.Shipping.*/  # Shipping integrations (UPS, Fixed, PickupInStore)
│   │   ├── Nop.Plugin.Tax.*/       # Tax calculations (Avalara, Fixed, ByCountry)
│   │   ├── Nop.Plugin.Sms.*/       # SMS delivery (Twilio)
│   │   ├── Nop.Plugin.ExternalAuth.*/  # OAuth (Facebook, Google)
│   │   ├── Nop.Plugin.MultiFactorAuth.*/ # 2FA (Google Authenticator)
│   │   ├── Nop.Plugin.Search.*/    # Search (Lucene)
│   │   ├── Nop.Plugin.Widgets.*/   # UI widgets (Analytics, Pixel, Jotform, Swiper)
│   │   ├── Nop.Plugin.DiscountRules.*/   # Discount logic (CustomerRoles, etc.)
│   │   ├── Nop.Plugin.ExchangeRate.*/    # Rate feeds (ECB, etc.)
│   │   └── Nop.Plugin.Misc.*/      # Miscellaneous (WebApi, Forums, News, Polls, etc.)
│   ├── Tests/
│   │   └── Nop.Tests/
│   │       ├── Nop.Core.Tests/     # Core library tests
│   │       ├── Nop.Data.Tests/     # Repository & migration tests
│   │       ├── Nop.Services.Tests/ # Service business logic tests
│   │       └── Nop.Web.Tests/      # Controller & model factory tests
│   ├── Directory.Build.props       # Common build settings (target framework, globals)
│   ├── NopCommerce.sln             # Solution file
│   └── deploy.cmd                  # Azure deployment helper
├── Dockerfile                      # Multi-stage Alpine image
├── docker-compose.yml              # Docker Compose (SQL Server + nopCommerce)
├── global.json                     # SDK version lock (10.0.100)
├── README.md
└── LICENSE.md
```

## Core Libraries

### Nop.Core (Foundation Layer)
**Purpose**: Base abstractions and utilities used across the application

**Key Folders**:
- `BaseEntity.cs` - Root entity class (all entities inherit)
- `Caching/` - Cache abstractions (`IStaticCacheManager`)
- `Domain/` - Domain models (entities)
- `Events/` - Event system (`IEventPublisher`, `IConsumer<T>`)
- `Http/` - HTTP context wrappers (`IStoreContext`, `IWorkContext`)
- `Infrastructure/` - Configuration, plugin discovery
- `Security/` - Secure random generation
- Utility classes: `CommonHelper`, `HashHelper`, `XmlHelper`, `MimeTypes`

### Nop.Data (Data Access Layer)
**Purpose**: Repository pattern, migrations, multi-provider database abstraction

**Key Folders**:
- `EntityRepository.cs` - Generic `IRepository<T>` implementation
- `Configuration/` - FluentMigrator migration mapping
- `DataProviders/` - Multi-database support (SQL Server, MySQL, PostgreSQL, SQLite)
- `Extensions/` - Query extensions (bulk operations, lazy loading)
- `Mapping/` - Fluent mapping configuration
- `Migrations/` - Upgrade paths (UpgradeTo440, UpgradeTo500, etc.)

**Key Files**:
- `IRepository<T>` - Generic repository interface
- `INopDataProvider` - Database provider abstraction
- `DataSettingsManager` - Connection string management

### Nop.Services (Business Logic Layer - 30+ Namespaces)
**Purpose**: Core business logic, domain services, event handling, external API integration

**Major Namespaces**:
- `Affiliates/` - Affiliate program management
- `ArtificialIntelligence/` - AI service integration (ChatGPT, Gemini, DeepSeek)
- `Catalog/` - Products, categories, manufacturers, attributes, specifications, reviews
- `Common/` - Addresses, generic attributes, countries, currencies
- `Customers/` - Customer profiles, authentication, roles, reward points
- `Directory/` - Countries, states, currencies, measures
- `Discounts/` - Discount rules and application
- `ExportImport/` - Bulk product/order export-import
- `Localization/` - Multi-language support, translations
- `Logging/` - Activity logging, audit trail
- `Media/` - Picture, video, download management
- `Messages/` - Email queue, templates, newsletters, SMS
- `Orders/` - Shopping cart, checkout, order lifecycle
- `Payments/` - Payment method integration
- `Plugins/` - Plugin discovery, loading, dependency management
- `Security/` - Permissions, ACL, authentication
- `Shipping/` - Warehouse, shipment, delivery date management
- `Stores/` - Multi-store configuration
- `Tax/` - Tax calculation
- `Themes/` - Theme resolution
- `Vendors/` - Vendor management

**Pattern**: Each service has interface (`IXxxService`) and implementation (`XxxService`)

### Nop.Web.Framework (Common Web Infrastructure)
**Purpose**: Shared MVC infrastructure, helpers, base classes

**Key Folders**:
- `Areas/` - Admin area routing
- `Controllers/` - Base controllers
- `Factories/` - Model factory interfaces and base classes
- `Mvc/` - Tag helpers, model binders, result types
- `Security/` - Authorization, captcha
- `Validators/` - Fluent validation rules
- `WebStoreContext.cs` - HTTP context wrapper
- `Themes/` - Theme resolution

## Presentation Layer

### Nop.Web (MVC Application)
**Purpose**: Public storefront and admin interface

**Key Folders**:
- `Areas/Admin/` - Admin controllers (60+), views, models
  - Controllers: Catalog, Orders, Customers, Shipping, Payments, Marketing, etc.
  - Models: `ProductModel`, `OrderModel`, `CustomerModel`, etc.
  - Views: Razor templates for admin pages
- `Controllers/` - Public storefront controllers (20+)
  - `ProductController`, `ShoppingCartController`, `CheckoutController`, etc.
- `Models/` - Public view models
- `Views/` - Public Razor templates
- `Themes/` - Theme folders (themes/default, themes/fabric, etc.)
  - Each theme has its own views, styles, scripts
- `wwwroot/` - Static assets
  - `lib/` - npm libraries (jQuery, Bootstrap, DataTables, etc.)
  - `bundles/` - Pre-built CSS/JS bundles (minified)
  - `images/`, `css/`, `js/` - Application assets
- `Plugins/` - Plugin loading system
- `App_Data/` - Application data (configuration, imports, exports)
- `Infrastructure/` - Startup configuration, dependency registration

**Plugin Loading**:
- Plugins are subdirectories under `wwwroot/Plugins/`
- Each plugin has `plugin.json` descriptor (metadata, version, dependencies)
- `IPluginManager` discovers and loads plugins at startup

## Plugin Architecture

**Structure** (each plugin):
```
Nop.Plugin.Payments.PayPalCommerce/
├── PayPalCommerceSettings.cs        # Plugin settings class
├── PayPalPaymentProcessor.cs        # IPaymentMethod implementation
├── Controllers/                     # Optional: Plugin admin pages
├── Views/                           # Optional: Razor views
├── plugin.json                      # Plugin descriptor (metadata, dependencies, permissions)
├── nop.plugin.json                  # Plugin configuration
└── Nop.Plugin.Payments.PayPalCommerce.csproj
```

**Plugin Types**:
- **Payment**: Implements `IPaymentMethod`, `IPlugin` (3 plugins)
- **Shipping**: Implements `IShippingRateComputationMethod` (3 plugins)
- **Tax**: Implements `ITaxProvider` (3 plugins)
- **Discount Rules**: Implements `IDiscountRequirementRule` (1 plugin)
- **Widget**: Implements `IWidget` (4 plugins)
- **Search**: Implements `ISearchProvider` (1 plugin)
- **Misc**: Various utilities, APIs, extensions (10+ plugins)

**Plugin Registration** (`plugin.json`):
```json
{
  "Group": "Payments",
  "Name": "PayPal Commerce",
  "SystemName": "Payments.PayPalCommerce",
  "Version": "5.0.0",
  "SupportedVersions": ["5.0"],
  "Installed": false,
  "Permissions": [
    {
      "Name": "Manage PayPal settings",
      "SystemName": "ManagePayPalPaymentSettings"
    }
  ]
}
```

## Test Projects

All test projects inherit `BaseNopTest` which provides:
- Full dependency injection container (all services pre-registered)
- SQLite in-memory database (auto-migrated)
- Sample data installation
- Mocked HTTP context, URL helper, temp data

**Test File Naming**: `{Feature}Tests.cs` or `{Service}Tests.cs`

**Test Naming**: `{MethodName}_{Scenario}_{ExpectedResult}`

Example:
```csharp
[TestFixture]
public class ProductServiceTests : BaseNopTest
{
    private IProductService _productService;
    
    [SetUp]
    public async Task Setup()
    {
        _productService = GetService<IProductService>();
    }
    
    [Test]
    public async Task GetProductById_WithValidId_ReturnsProduct()
    {
        // Arrange
        var productId = 1;
        
        // Act
        var product = await _productService.GetProductByIdAsync(productId);
        
        // Assert
        Assert.IsNotNull(product);
        Assert.AreEqual(productId, product.Id);
    }
}
```

## Configuration & Environment

- **appsettings.json** - Connection strings, logging, caching, plugin settings
- **appsettings.Development.json** - Development overrides
- **launchSettings.json** - IIS/Kestrel profiles for local development
- **Docker**: See `Dockerfile` and `docker-compose.yml` for containerization

## Key Patterns & Conventions

### Service Discovery & DI Registration
- Plugins register services in `ConfigureServices()` or via `PluginDescriptor`
- Auto-discovery of `IPlugin`, `IConsumer<T>`, model factories, payment methods, etc.

### Event-Driven Communication
- Event publishers and consumers loosely coupled
- In-memory event bus (synchronous, in-process)
- Examples: `EntityInsertedEvent<T>`, `OrderStatusChangedEvent`, `ShipmentSentEvent`

### Multi-Store & Multi-Tenant
- `StoreId` column in most tables for store-scoped data
- `IStoreContext` provides current store
- Shared global data (countries, languages) not store-scoped

### Model Factories
- Separate factory classes for public (`IProductModelFactory`) and admin (`IProductModelFactory`)
- Encapsulate complex view model construction
- Keep controllers thin

### Repository Caching
- `IRepository<T>.GetByIdAsync()` accepts `getCacheKey` parameter
- Built-in support for query result caching
- Cache invalidation on entity updates/deletes

### Settings
- Store settings in database via `ISetting` interface
- Access via `ISettingService.LoadSettingAsync<T>()`
- Strongly-typed settings classes per feature

## Summary

**Dependency Direction** (no circular dependencies):
```
Nop.Web → Nop.Web.Framework → Nop.Services → Nop.Data → Nop.Core
Plugins → Nop.Services, Nop.Web.Framework, Nop.Core
```

**When Adding a Feature**:
1. Define domain models in `Nop.Core/Domain/`
2. Add migration in `Nop.Data/Migrations/`
3. Implement service in `Nop.Services/{Feature}/`
4. Create model factory in `Nop.Web.Framework/Factories/`
5. Add controller & views in `Nop.Web/Areas/Admin/` or `Nop.Web/Controllers/`
6. Register in DI container (Autofac)
7. Write tests in `Nop.Tests/Nop.Services.Tests/`
