# nopCommerce As-Is Architecture Document

**Last Updated**: August 13, 2026  
**Version**: 5.0  
**Scope**: Complete architectural overview of nopCommerce monolithic e-commerce platform

---

## Executive Summary

nopCommerce is a **monolithic ASP.NET Core MVC application** with a layered three-tier architecture and plugin-based extensibility. Despite the engineering standards documenting Kafka and MQTT integration, the **actual implementation contains no message brokers**—all inter-service communication is in-process and synchronous. The system provides a production-ready e-commerce platform with multi-database support (SQL Server, MySQL, PostgreSQL), comprehensive business logic across 38+ service namespaces, and extensible plugin architecture (32+ plugins).

---

## 1. Architectural Layers

### 1.1 Layered Architecture (Dependency Direction)

```
┌─────────────────────────────────────────────────────┐
│  Nop.Web (MVC Application)                          │
│  - Public Controllers: ProductController, etc.      │
│  - Admin Controllers: 60+ admin endpoints           │
│  - Views: Razor templates                           │
│  - Static Assets: CSS, JavaScript, Images           │
└──────────────────────┬──────────────────────────────┘
                       │
┌──────────────────────▼──────────────────────────────┐
│  Nop.Web.Framework (Shared Web Infrastructure)      │
│  - Model Factories (IProductModelFactory, etc.)     │
│  - Base Controllers, Tag Helpers                    │
│  - Validation Rules, Security                       │
└──────────────────────┬──────────────────────────────┘
                       │
┌──────────────────────▼──────────────────────────────┐
│  Nop.Services (Business Logic)                      │
│  - 38+ service namespaces                           │
│  - Domain logic, external API calls                 │
│  - Event publishing (IEventPublisher)               │
└──────────────────────┬──────────────────────────────┘
                       │
┌──────────────────────▼──────────────────────────────┐
│  Nop.Data (Data Access Layer)                       │
│  - Generic Repository: IRepository<T>               │
│  - Multi-provider ORM: linq2db 6.2.1                │
│  - FluentMigrator 8.0.1 schema management           │
└──────────────────────┬──────────────────────────────┘
                       │
┌──────────────────────▼──────────────────────────────┐
│  Nop.Core (Foundation)                              │
│  - Base Entity, Domain Models                       │
│  - Event abstractions (IEventPublisher, IConsumer)  │
│  - Configuration, Caching abstractions              │
└─────────────────────────────────────────────────────┘
```

**Deployment Model**: Single monolithic process (Kestrel host)

### 1.2 Plugin Architecture

Plugins extend the platform via well-defined interfaces:

```
Nop.Plugin.Payments.* → IPaymentMethod
Nop.Plugin.Shipping.* → IShippingRateComputationMethod
Nop.Plugin.Tax.* → ITaxProvider
Nop.Plugin.DiscountRules.* → IDiscountRequirementRule
Nop.Plugin.Widgets.* → IWidget
Nop.Plugin.Search.* → ISearchProvider
Nop.Plugin.MultiFactorAuth.* → IMultiFactorAuthenticationMethod
Nop.Plugin.ExternalAuth.* → IExternalAuthenticationMethod
Nop.Plugin.Misc.* → IPlugin (general-purpose)
```

Plugin Discovery & Loading: Automatic via `IPluginManager` at startup, DI container registration per plugin.

---

## 2. Services Architecture (38+ Namespaces)

### 2.1 Core Business Logic Services

| Service Namespace | Responsibility | Key Entities |
|---|---|---|
| **Catalog** | Product management, pricing, attributes, reviews | Product, Category, Manufacturer, ProductAttribute, TierPrice, ProductReview |
| **Orders** | Shopping cart, checkout workflow, order lifecycle | Order, OrderItem, ShoppingCartItem, ShoppingCart, Shipment |
| **Customers** | Customer profiles, authentication, roles, rewards | Customer, CustomerRole, CustomerPassword, RewardPoints |
| **Payments** | Payment method integration, transaction processing | PaymentMethod (plugin-based) |
| **Shipping** | Warehouse management, shipment tracking, delivery dates | Warehouse, ShippingMethod, Shipment, DeliveryDate, PickupPoint |
| **Tax** | Tax calculation and rate management | TaxCategory, TaxRate (plugin-based providers) |
| **Messages** | Email templates, queue management, SMS, newsletters | EmailAccount, MessageTemplate, QueuedEmail, NewsLetterSubscription |
| **Localization** | Multi-language support, resource translation | Language, LocaleStringResource, LocalizedProperty |
| **Common** | Shared data: addresses, currencies, countries | Address, GenericAttribute, Country, StateProvince |
| **Directory** | Exchange rates, currencies, measures | Currency, MeasureDimension, MeasureWeight |
| **Discounts** | Discount rules and application | Discount, DiscountUsageHistory (with IDiscountRequirementRule plugins) |
| **Security** | Permissions, ACL, authorization | PermissionRecord, AclRecord |
| **Media** | Picture management, downloads, file storage | Picture, Download, DownloadActivation |
| **Logging** | Activity logging, audit trail | Log, ActivityLog |
| **Themes** | Theme resolution and switching | (Dynamic theme selection) |
| **Seo** | URL records, slug generation | UrlRecord |
| **ExportImport** | Bulk import/export (XML, XLSX) | (File-based, see §3.3) |
| **ArtificialIntelligence** | AI provider integration (ChatGPT, Gemini, DeepSeek) | (External API calls) |
| **Plugins** | Plugin discovery, loading, dependency management | (IPlugin interface) |
| **ScheduleTasks** | Background job scheduling and execution | ScheduleTask |
| **Configuration** | Store settings, feature toggles | (ISetting interface) |
| **Caching** | Cache management abstraction | (IStaticCacheManager) |
| **Gdpr** | Customer data privacy and deletion | GdprRequest |
| **Vendors** | Multi-vendor support | Vendor |
| **Affiliates** | Affiliate program management | Affiliate, AffiliateRegisterRequest |
| **Blogs, Topics, Forums, News, Polls, Menus** | Content management | (Respective domain entities) |

### 2.2 Service Instantiation Pattern

All services use constructor dependency injection with scoped lifetime per HTTP request:

```csharp
// Example: Product Service
public interface IProductService
{
    Task<Product> GetProductByIdAsync(int productId);
    Task<IList<Product>> GetAllProductsAsync(...);
    Task<IPagedList<Product>> GetAllPagedAsync(...);
    Task InsertProductAsync(Product product);
    Task UpdateProductAsync(Product product);
    Task DeleteProductAsync(Product product);
}

// Registered as:
services.AddScoped<IProductService, ProductService>();

// Injected into controllers/other services:
public class ProductController
{
    private readonly IProductService _productService;
    
    public ProductController(IProductService productService)
    {
        _productService = productService;
    }
    
    public async Task<IActionResult> GetProduct(int id)
    {
        var product = await _productService.GetProductByIdAsync(id);
        return View(product);
    }
}
```

---

## 3. Communication Patterns

### 3.1 Synchronous In-Process Communication

**Primary Pattern**: Direct service-to-service method calls via dependency injection.

**HTTP Request Flow**:
```
HTTP Request
  ↓
[Kestrel] ASP.NET Core Middleware Pipeline
  ↓
[Controller] (thin, delegates to services)
  ↓
[Service Layer] (business logic, calls repository + other services)
  ↓
[Repository Layer] (IRepository<T>, LINQ queries)
  ↓
[Database] (SQL Server / MySQL / PostgreSQL / SQLite)
  ↓
HTTP Response (JSON / HTML / Redirect)
```

**All I/O is async**:
- Database calls: `await _repo.GetByIdAsync(id)`
- HTTP calls to external APIs: `await _httpClient.GetAsync(...)`
- File I/O: `await System.IO.File.ReadAsync(...)`

**Response Timeouts**: Standard ASP.NET Core timeout (~100s by default, configurable per endpoint)

### 3.2 Asynchronous In-Memory Event System

**Event-Driven Architecture** (Synchronous Publishing, Async Handling):

Publisher:
```csharp
// IEventPublisher (singleton)
public async Task PublishAsync<TEvent>(TEvent @event) where TEvent : class
{
    // Resolve all consumers for this event type
    var consumers = EngineContext.Current.ResolveAll<IConsumer<TEvent>>().ToList();
    
    foreach (var consumer in consumers)
    {
        try
        {
            await consumer.HandleEventAsync(@event);
            if (@event is IStopProcessingEvent stopEvent && stopEvent.StopProcessing)
                break; // Short-circuit if event marks as stop
        }
        catch (Exception ex)
        {
            // Log error but continue with other consumers
            await _logger.ErrorAsync($"Error in {consumer.GetType().Name}", ex);
        }
    }
}
```

Consumer:
```csharp
public class OrderStatusChangedEventConsumer : IConsumer<OrderStatusChangedEvent>
{
    private readonly IMessageService _messageService;
    
    public OrderStatusChangedEventConsumer(IMessageService messageService)
    {
        _messageService = messageService;
    }
    
    public async Task HandleEventAsync(OrderStatusChangedEvent @event)
    {
        // Handle event
        await _messageService.SendOrderStatusChangedEmailAsync(@event.Order);
    }
}
```

**Event Registration** (Auto-discovered in DI container):
```csharp
var consumers = typeFinder.FindClassesOfType(typeof(IConsumer<>)).ToList();
foreach (var consumer in consumers)
{
    foreach (var findInterface in consumer.FindInterfaces(..., typeof(IConsumer<>)))
    {
        services.AddScoped(findInterface, consumer);
    }
}
```

**Events Published in nopCommerce**:

| Event | When Fired | Consumers |
|---|---|---|
| `EntityInsertedEvent<T>` | Entity inserted via repository | Cache invalidation, logging |
| `EntityUpdatedEvent<T>` | Entity updated via repository | Cache invalidation, logging, SEO slug update |
| `EntityDeletedEvent<T>` | Entity deleted via repository | Cache invalidation, logging |
| `OrderStatusChangedEvent` | Order status changes | Email notification, affiliate commission |
| `ShipmentSentEvent` | Shipment marked as sent | Customer notification email |
| `CustomerCreatedEvent` | New customer registered | Welcome email, point assignment |
| `CustomerDeletedEvent` | Customer deleted (GDPR) | Clean up related data |
| `EmailSubscribedEvent` | Newsletter subscription | Add to mailing list |
| `EmailUnsubscribedEvent` | Newsletter unsubscription | Remove from mailing list |
| `ModelPreparedEvent<T>` | MVC model prepared for view | Plugin customization hooks |
| `ModelReceivedEvent<T>` | MVC model received from view | Plugin customization hooks |
| `AppStartedEvent` | Application startup complete | Plugin initialization |

**Execution Model**: Sequential, in-process, synchronous publish → async consume

**Limitation**: Events are in-memory only. If application crashes/restarts, unpublished or in-flight events are lost (no persistence).

### 3.3 No Message Brokers (Kafka / MQTT)

**Critical Finding**: Despite the engineering standards document referencing integration tests for Kafka and MQTT brokers, the actual codebase **contains zero implementations** of:
- Kafka producer/consumer
- MQTT client/publisher
- Message broker configuration
- NuGet dependencies: `Confluent.Kafka`, `MQTTnet`, etc.

**Why?**: The engineering standards were written anticipating a microservices architecture with distributed messaging. The actual implementation remains a monolithic, in-process system.

**Specification Mismatch**: The testing standards state: "Integration tests use Testcontainers for SQL Server, Kafka, and the MQTT broker." However, only SQL Server testcontainers are used; Kafka/MQTT testcontainers do not exist in the codebase.

---

## 4. Database Ownership & Schema

### 4.1 Multi-Provider Support

Single codebase supports multiple database engines via **linq2db 6.2.1**:

| Provider | Driver | Version | Usage |
|---|---|---|---|
| **SQL Server** | Microsoft.Data.SqlClient | 2019+ | Primary (recommended) |
| **MySQL** | MySqlConnector | 5.7+ | Alternative |
| **PostgreSQL** | Npgsql | 12+ | Alternative |
| **SQLite** | Built-in | (any) | Testing only |

Provider auto-detection via `DataSettingsManager.LoadSettings()` from `appsettings.json` or `App_Data/appSettings.json`.

### 4.2 Entity Ownership by Service

All entities inherit from `BaseEntity` (int Id primary key, soft-delete via DeletedProperty).

| Service | Primary Entities | Table Ownership |
|---|---|---|
| **Catalog** | Product, Category, Manufacturer, ProductAttribute, SpecificationAttribute, TierPrice, ProductReview, ProductSpecificationAttribute | Own tables; relationships via foreign keys |
| **Orders** | Order, OrderItem, ShoppingCartItem, ShoppingCart, Shipment, ShipmentItem | Own tables; FK to Product (Catalog ownership) |
| **Customers** | Customer, CustomerRole, CustomerPassword, CustomerAddresses | Own tables; relationships via PK/FK |
| **Payments** | PaymentMethod (plugin-defined) | No direct ownership; plugin defines |
| **Shipping** | Warehouse, ShippingMethod, DeliveryDate, PickupPoint | Own tables; FK to Country |
| **Tax** | TaxCategory, TaxRate | Own tables |
| **Messages** | EmailAccount, MessageTemplate, QueuedEmail, NewsLetterSubscription, EmailSubscription | Own tables; FK to Customer |
| **Localization** | Language, LocaleStringResource, LocalizedProperty | Own tables; LocalizedProperty has generic FK to any entity |
| **Common** | Address, GenericAttribute, Country, StateProvince, Currency, MeasureDimension, MeasureWeight | Own tables; GenericAttribute is generic FK storage |
| **Logging** | Log, ActivityLog | Own tables; ActivityLog has generic FK |
| **Security** | PermissionRecord, AclRecord, UrlRecord | Own tables; UrlRecord maps URLs to entities |
| **Media** | Picture, Download, DownloadActivation | Own tables; Picture stored as BLOB or file reference |
| **Caching** | (Not persisted; in-memory only) | N/A |
| **ScheduleTasks** | ScheduleTask | Own table; stores job metadata and run history |
| **Discounts** | Discount, DiscountUsageHistory, DiscountRequirement | Own tables; IDiscountRequirementRule plugin-defined |
| **Gdpr** | GdprRequest | Own table; audit trail for data deletion requests |
| **Vendors** | Vendor, VendorAttribute | Own tables |
| **Affiliates** | Affiliate, AffiliateRegisterRequest | Own tables |
| **FilterLevels** | FilterLevel, FilterLevelValue | Own tables |
| **PriceLists** | PriceList, PriceListLine | Own tables |
| **Reminders** | ReminderRule | Own table |

### 4.3 Repository Pattern & Multi-Store Isolation

**Generic Repository Interface** (`IRepository<T>`):

```csharp
public interface IRepository<TEntity> where TEntity : BaseEntity
{
    // Single operations
    Task<TEntity> GetByIdAsync(int? id, 
        Func<ICacheKeyService, CacheKey> getCacheKey = null, 
        bool includeDeleted = true, bool useShortTermCache = false);
    
    // Batch operations with LINQ predicates
    Task<IList<TEntity>> GetAllAsync(
        Func<IQueryable<TEntity>, IQueryable<TEntity>> func = null,
        Func<ICacheKeyService, CacheKey> getCacheKey = null, 
        bool includeDeleted = true);
    
    // Pagination
    Task<IPagedList<TEntity>> GetAllPagedAsync(
        Func<IQueryable<TEntity>, IQueryable<TEntity>> func = null,
        int pageIndex = 0, int pageSize = int.MaxValue, 
        bool getOnlyTotalCount = false, bool includeDeleted = true);
    
    // CRUD
    Task InsertAsync(TEntity entity, bool publishEvent = true);
    Task UpdateAsync(TEntity entity, bool publishEvent = true);
    Task DeleteAsync(TEntity entity, bool publishEvent = true);
    Task InsertAsync(IList<TEntity> entities, bool publishEvent = true);
    Task UpdateAsync(IList<TEntity> entities, bool publishEvent = true);
    Task DeleteAsync(IList<TEntity> entities, bool publishEvent = true);
    
    // Batch delete by predicate
    Task<int> DeleteAsync(Expression<Func<TEntity, bool>> predicate);
    
    // Direct table access
    IQueryable<TEntity> Table { get; }
    IAsyncEnumerable<TEntity> GetEachAsync(Expression<Func<TEntity, bool>> predicate = null);
}
```

**Multi-Store Isolation** (Logical, not physical):
- Most tables include `StoreId` column for logical separation
- `IStoreMappingService` manages store-scoped associations
- Query filtering by `StoreId` at service layer (not enforced at database level)
- Example: `products.Where(p => p.StoreId == currentStore.Id)`

**Cache Integration**:
- Repository methods accept optional `getCacheKey` parameter
- Cache automatically invalidated on entity insert/update/delete
- Multi-layer cache support: In-Process (`MemoryCache`), Redis, or SQL Server distributed cache

### 4.4 Schema Versioning & Migrations

**Migration Framework**: FluentMigrator 8.0.1

**Upgrade Path Naming Convention**:
```
src/Libraries/Nop.Data/Migrations/
├── UpgradeTo440Migration.cs
├── UpgradeTo450Migration.cs
├── UpgradeTo500Migration.cs
├── UpgradeTo510Migration.cs
└── ... (incrementally versioned)
```

**Migration Attributes**:
```csharp
[NopMigration("2024/01/15 00:00:00", "Add new feature table", MigrationVersionRange.All)]
public class AddMyFeatureMigration : Migration
{
    public override void Up()
    {
        Create.Table("MyFeature")
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("StoreId").AsInt32().NotNullable().WithDefaultValue(0)
            .WithColumn("Name").AsString(255).NotNullable()
            .WithColumn("Active").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("CreatedOnUtc").AsDateTime2().NotNullable();
        
        Create.Index("IX_MyFeature_StoreId").OnTable("MyFeature").OnColumn("StoreId");
    }
    
    public override void Down()
    {
        Delete.Table("MyFeature");
    }
}
```

**Execution**: Migrations run automatically on app startup via `NopDbStartup.cs`.

---

## 5. File Processing Pipelines

### 5.1 Export/Import Service (`Nop.Services.ExportImport`)

**Supported Formats**: XML, XLSX (Excel), TXT (delimited)

**Export Operations**:

| Entity | Formats | Method | Notes |
|---|---|---|---|
| **Products** | XML, XLSX | `ExportProductsToXmlAsync()`, `ExportProductsToXlsxAsync()` | Includes attributes, specifications, tier prices, images |
| **Orders** | XML, XLSX | `ExportOrdersToXmlAsync()`, `ExportOrdersToXlsxAsync()` | Includes order items, shipments |
| **Customers** | XML, XLSX | `ExportCustomersToXmlAsync()`, `ExportCustomersToXlsxAsync()` | Includes addresses, attributes |
| **Categories** | XML, XLSX | `ExportCategoriesToXmlAsync()`, `ExportCategoriesToXlsxAsync()` | Hierarchical category structure |
| **Manufacturers** | XML, XLSX | `ExportManufacturersToXmlAsync()`, `ExportManufacturersToXlsxAsync()` | Manufacturer details |
| **Newsletter Subscribers** | TXT | `ExportNewsLetterSubscribersToTxtAsync()` | Email addresses (one per line) |
| **GDPR Data** | XLSX | `ExportCustomerGdprInfoToXlsxAsync()` | Full customer data for GDPR requests |
| **Reports** | XLSX | Sales Summary, Low Stock, Best Sellers, Never Sold, Country Sales | Admin reporting |

**Import Operations**:

| Entity | Format | Method | Notes |
|---|---|---|---|
| **Products** | XLSX | `ImportProductsFromXlsxAsync()` | Handles attributes, images (download from remote URLs), specifications, tier prices |
| **Orders** | XLSX | `ImportOrdersFromXlsxAsync()` | Bulk order creation |
| **Customers** | XLSX | `ImportCustomersFromXlsxAsync()` | Bulk customer creation |
| **Categories** | XLSX | `ImportCategoriesFromXlsxAsync()` | Category hierarchy import |
| **Manufacturers** | XLSX | `ImportManufacturersFromXlsxAsync()` | Manufacturer import |
| **Newsletter Subscribers** | TXT | `ImportNewsLetterSubscribersFromTxtAsync()` | Email addresses (one per line) |
| **States** | TXT | `ImportStatesFromTxtAsync()` | State/province list |
| **Filter Level Values** | XLSX | `ImportFilterLevelValuesFromXlsxAsync()` | Product filter options |
| **Price Lists** | XLSX | `ImportPriceListsFromXlsxAsync()` | Price list management |

**Configuration** (`CatalogSettings`):
- `ExportImportProductAttributes` - Include product attributes
- `ExportImportProductSpecificationAttributes` - Include specifications
- `ExportImportTierPrices` - Include tier pricing
- `ExportImportAllowDownloadImages` - Download remote images during import
- `ExportImportSplitProductsFile` - Split large export files
- `ExportImportProductsCountInOneFile` - Batch size (default: 500 products per file)
- `ExportImportRelatedEntitiesByName` - Use names vs IDs for relationships

### 5.2 Media Processing Pipeline (`Nop.Services.Media`)

**Picture Service** (`IPictureService`):
- Upload: `InsertPictureAsync()` → stores as BLOB or file reference
- Retrieve: `GetPictureByIdAsync()` → from database or file system
- Delete: `DeletePictureAsync()` → remove from storage
- Resize: `CreateThumbAsync()` → generate thumbnails
- URL: `GetPictureUrlAsync()` → CDN-ready URL

**Image Processing Libraries**:
- **SkiaSharp 3.119.4**: Bitmap scaling, format conversion, watermarking
- **Svg.Skia 3.0.6**: SVG rendering to bitmap
- **ImageMagick** (optional plugin): Advanced image processing

**Document Generation**:
- **PdfRpt.Core 1.5.15**: PDF generation (reports, invoices, packing slips)
- **ClosedXML 0.105.0**: Excel generation (exports, reports)

**File Storage**:
- **Default**: File system (`wwwroot/images/`)
- **Azure Blob Storage**: `Nop.Plugin.Misc.AzureBlob` (plugin-based)
- **Cloudflare Images**: `Nop.Plugin.Misc.CloudflareImages` (plugin-based)

**elFinder Integration** (`Nop.Services.Media.elFinder`):
- File browser & manager
- Upload, download, organize files
- ACL enforcement (admin vs customer access)

### 5.3 Background Job Scheduler (`Nop.Services.ScheduleTasks`)

**Scheduled Tasks** (12+ built-in, extensible via plugins):

| Task | Interval | Purpose |
|---|---|---|
| **QueuedMessagesSendTask** | 60 seconds | Send queued emails from database |
| **DeleteGuestsTask** | 600 seconds | Delete guest customer accounts |
| **ClearLogTask** | 3600 seconds (1 hour) | Truncate Log table (cleanup) |
| **KeepAliveTask** | 300 seconds | Ping app to prevent pool recycle |
| **UpdateExchangeRateTask** | 604800 seconds (7 days) | Fetch exchange rates from ECB |
| **ClearCacheTask** | Configurable | Clear static cache |
| **DeleteInactiveCustomersTask** | Configurable | GDPR: Delete inactive customers |
| **AutoCancelOrdersTask** | Configurable | Auto-cancel unpaid orders after X days |
| **ProcessAbandonedCartsTask** | Configurable | Send follow-up emails for abandoned carts |
| **ProcessPendingOrdersTask** | Configurable | Send follow-up emails for pending orders |
| **ProcessIncompleteRegistrationsTask** | Configurable | Send registration reminders |
| **ResetLicenseCheckTask** | Configurable | License validation |

**Execution Model**:
```
ScheduleTask Entity (Database)
  ↓
TaskScheduler (App Startup)
  ├─ Creates TaskThread per task
  └─ Each TaskThread has timer
       ↓
       [Timer Fires Every N Seconds]
       ↓
       HTTP GET to /schedule/runtask?taskName=...
       ↓
       [Executes in isolated HTTP request context]
       ↓
       Updates ScheduleTask.LastStartUtc, LastEndUtc, LastSuccessUtc
```

**Execution Isolation**: Tasks are invoked via HTTP to prevent blocking the main application thread.

**Error Handling**:
- Exceptions logged to Activity Log
- Task can be marked with `StopOnError = false` to continue on failure
- Retry logic via `ScheduleTask.StartTimeUtc` (reschedule if last run timed out)

---

## 6. External API Integrations

### 6.1 Payment Gateways (Plugin-Based)

**Interface**: `IPaymentMethod`

| Plugin | Integration | Method |
|---|---|---|
| **Nop.Plugin.Payments.PayPalCommerce** | PayPal Commerce REST API | HTTP REST |
| **Nop.Plugin.Payments.Manual** | Offline (no API) | Local |
| **Nop.Plugin.Payments.CheckMoneyOrder** | Offline (no API) | Local |

**Sync Contract**: Payment processing is synchronous; customer waits for authorization response before order confirmation.

### 6.2 Shipping Providers (Plugin-Based)

**Interface**: `IShippingRateComputationMethod`

| Plugin | Integration | Method | Sync/Async |
|---|---|---|---|
| **Nop.Plugin.Shipping.UPS** | UPS Rating APIs | HTTP REST | Sync (real-time rate lookup) |
| **Nop.Plugin.Shipping.FixedByWeightByTotal** | Local database rules | Local | Sync |
| **Nop.Plugin.Pickup.PickupInStore** | Local stores | Local | Sync |

**Contract**: Shipping rates requested during checkout; response must be fast (<2s target).

### 6.3 Tax Providers (Plugin-Based)

**Interface**: `ITaxProvider`

| Plugin | Integration | Method | Sync/Async |
|---|---|---|---|
| **Nop.Plugin.Tax.Avalara** | Avalara AvaTax REST API | HTTP REST | Sync (real-time tax calculation) |
| **Nop.Plugin.Tax.FixedOrByCountryStateZip** | Local database rules | Local | Sync |

### 6.4 Artificial Intelligence Integration

**Service**: `IArtificialIntelligenceService` (`Nop.Services.ArtificialIntelligence`)

**Supported Providers**:

| Provider | REST Endpoint | Use Cases | Auth |
|---|---|---|---|
| **OpenAI ChatGPT** | `https://api.openai.com/v1/chat/completions` | Generate product descriptions, meta tags, Q&A | API Key (Bearer token) |
| **Google Gemini** | `https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent` | Same as ChatGPT | API Key |
| **DeepSeek** | `https://api.deepseek.com/chat/completions` | Same as ChatGPT | API Key |

**Sync/Async**: Asynchronous HTTP calls with configurable timeout.

**Configuration** (`ArtificialIntelligenceSettings`):
- Selected Provider (OpenAI, Gemini, DeepSeek)
- API Key (encrypted in database)
- Model selection (e.g., `gpt-4`, `gemini-pro`)
- Temperature, max tokens, language settings

**Usage**:
```csharp
public async Task<string> GenerateProductDescriptionAsync(Product product)
{
    var prompt = $"Write a product description for {product.Name}";
    var response = await _aiService.GenerateTextAsync(prompt);
    return response;
}
```

### 6.5 Email/SMS Services (Plugins)

| Plugin | Service | Protocol | Async |
|---|---|---|---|
| **Nop.Plugin.Misc.Brevo** | Brevo (Sendinblue) | HTTP REST API | Async (queued) |
| **Nop.Plugin.Sms.Twilio** | Twilio | HTTP REST API | Async (queued) |

**Flow**: Service enqueues message → `QueuedMessagesSendTask` periodically sends.

### 6.6 Search (Plugin-Based)

**Nop.Plugin.Search.Lucene**:
- **Index**: Local Lucene index on disk
- **Indexer**: Triggered on product insert/update/delete events
- **Query**: Full-text search via `ISearchProvider.SearchAsync()`
- **Sync/Async**: Async search queries

### 6.7 Exchange Rates (Plugin-Based)

**Nop.Plugin.ExchangeRate.EcbExchange**:
- **API**: European Central Bank REST endpoint
- **Schedule**: `UpdateExchangeRateTask` runs every 7 days
- **Sync/Async**: Sync HTTP call (scheduled task context)
- **Failure Handling**: Retry logic, fallback to cached rates

### 6.8 External Authentication (Plugins)

| Plugin | Provider | Protocol |
|---|---|---|
| **Nop.Plugin.ExternalAuth.Facebook** | Facebook OAuth | OAuth 2.0 |
| **Nop.Plugin.ExternalAuth.Google** | Google Sign-In | OAuth 2.0 |

### 6.9 Multi-Factor Authentication (Plugin)

**Nop.Plugin.MultiFactorAuth.GoogleAuthenticator**:
- TOTP (Time-based One-Time Password)
- No external API; client-side verification

### 6.10 File Storage (Plugins)

| Plugin | Storage | Protocol | Use |
|---|---|---|---|
| **Default** | File System | Local I/O | Development, on-premise |
| **Nop.Plugin.Misc.AzureBlob** | Azure Blob Storage | HTTP REST (Azure SDK) | Cloud |
| **Nop.Plugin.Misc.CloudflareImages** | Cloudflare | HTTP REST | CDN + image optimization |

---

## 7. Dependency Injection & Service Registration

### 7.1 Container: Autofac 10.0.0 + ASP.NET Core DI

**Registration Order**:
1. ASP.NET Core `IServiceCollection` (built-in DI)
2. Autofac module system (for advanced scenarios)
3. Plugin-based custom registrations

**Lifetimes**:
- **Singleton**: Caches, event publisher (application-wide)
- **Scoped**: Services, repositories (per HTTP request)
- **Transient**: Temporary objects, factories (new instance each time)

**Service Registration Example**:
```csharp
// Core libraries
services.AddSingleton<IStaticCacheManager, MemoryCacheManager>();
services.AddScoped<IProductService, ProductService>();
services.AddScoped(typeof(IRepository<>), typeof(EntityRepository<>));

// Event consumers (auto-discovered)
var consumers = typeFinder.FindClassesOfType(typeof(IConsumer<>));
foreach (var consumer in consumers)
    services.AddScoped(consumerInterface, consumer);

// Plugins load custom registrations
foreach (var plugin in _pluginManager.GetPlugins())
{
    if (plugin is IPlugin pluginService)
        pluginService.Configure(services);
}
```

### 7.2 Plugin Registration

**Interface**: `IPlugin` and `IConfigurable`

```csharp
public class MyPlugin : BasePlugin, IPlugin, IConfigurable
{
    public void Configure(IServiceCollection services)
    {
        // Register plugin-specific services
        services.AddScoped<IMyCustomService, MyCustomService>();
        services.AddScoped(typeof(IConsumer<>), typeof(MyEventConsumer<>));
    }
    
    public Task InstallAsync() { /* Create tables, permissions */ }
    public Task UninstallAsync() { /* Drop tables, clean up */ }
}
```

---

## 8. Technology Stack Summary

| Layer | Technology | Version | Purpose |
|---|---|---|---|
| **Runtime** | .NET | 10 (LTS) | Server runtime |
| **Language** | C# | 13 | Language with nullable reference types |
| **Web Framework** | ASP.NET Core MVC | 10 | HTTP server, routing, controllers, views |
| **Host** | Kestrel | In-process | HTTP server engine |
| **ORM** | linq2db | 6.2.1 | Data access, LINQ-to-database |
| **Schema** | FluentMigrator | 8.0.1 | Database migrations |
| **DI** | Autofac | 10.0.0 | Dependency injection |
| **Validation** | FluentValidation | 12.1.1 | Server + client-side validation |
| **Mapping** | Mapster | 10.0.9 | Object-to-object mapping (DTOs) |
| **Serialization** | Newtonsoft.Json | (latest) | JSON ser/deser |
| **Caching** | MemoryCache / Redis | 9.0.9 | In-process + distributed cache |
| **Images** | SkiaSharp | 3.119.4 | Image scaling, format conversion |
| **SVG** | Svg.Skia | 3.0.6 | SVG rendering |
| **Excel** | ClosedXML | 0.105.0 | XLSX generation/parsing |
| **PDF** | PdfRpt.Core | 1.5.15 | PDF generation (reports) |
| **Email** | MailKit | 4.13.0 | SMTP client |
| **HTML Minification** | WebMarkupMin | 2.20.0 | Compress HTML responses |
| **CSS/JS Bundling** | WebOptimizer | 3.0.477 | Minify, bundle CSS/JS |
| **Frontend: Framework** | Bootstrap | 4.6.0 | CSS framework |
| **Frontend: jQuery** | jQuery | 3.7.1 | DOM manipulation |
| **Frontend: Tables** | DataTables | 2.1.8 | Interactive data tables |
| **Frontend: Charts** | Chart.js | 4.5.0 | Charts and graphs |
| **Frontend: Rich Text** | Summernote | 0.9.1 | HTML editor |
| **Frontend: Date/Time** | Moment.js | 2.30.1 | Date formatting |
| **Frontend: i18n** | Globalize | 1.7.0 | Internationalization |
| **Frontend: Upload** | FilePond | 4.32.9 | File upload component |
| **Frontend: UI Theme** | AdminLTE | 3.2.0 | Admin dashboard theme |
| **Frontend: Icons** | Font Awesome | 7.0.1 | Icon library |

---

## 9. Architectural Patterns & Principles

### 9.1 Patterns in Use

| Pattern | Implementation | Example |
|---|---|---|
| **Layered Architecture** | Core → Data → Services → Web | All services depend on repositories, not vice versa |
| **Repository Pattern** | `IRepository<T>` generic abstraction | `IProductRepository` → `EntityRepository<Product>` |
| **Dependency Injection** | Constructor-based (scoped/singleton) | `IProductService _service` |
| **Model Factory** | Separate DTO construction logic | `IProductModelFactory.PrepareProductModelAsync()` |
| **Event-Driven** | In-memory pub-sub via `IEventPublisher` | Product insert triggers `EntityInsertedEvent<Product>` |
| **Plugin Architecture** | Interface-based extensibility | `IPaymentMethod`, `IShippingRateComputationMethod` |
| **Async/Await** | All I/O is async | `await _repo.GetByIdAsync(id)` |
| **Multi-Store** | Logical isolation via `StoreId` | Query filtering by store context |
| **Cache-Aside** | Repository supports optional caching | `GetByIdAsync(id, getCacheKey: () => key)` |
| **Settings** | Strongly-typed, database-persisted | `CatalogSettings`, `OrderSettings` |

### 9.2 SOLID Principles

| Principle | Adherence | Notes |
|---|---|---|
| **Single Responsibility** | High | Each service has focused domain responsibility |
| **Open/Closed** | High | Plugin architecture allows extension without modification |
| **Liskov Substitution** | High | Interface contracts are well-defined |
| **Interface Segregation** | High | Lean, focused interfaces (e.g., `IPaymentMethod`, `IProductService`) |
| **Dependency Inversion** | High | All dependencies via abstractions (interfaces), not concrete types |

### 9.3 Security Principles (OWASP)

| Control | Implementation |
|---|---|
| **Parameterized Queries** | linq2db LINQ-to-SQL automatically parameterizes; no string concatenation |
| **Input Validation** | FluentValidation on all API boundaries |
| **Authorization** | ACL records per resource; permission checks in services |
| **Secrets** | Never hardcoded; read from `appsettings.json` or encrypted database settings |
| **Encryption** | HTTPS enforced; sensitive settings encrypted in database |
| **Audit Logging** | Activity log captures user actions with timestamps and correlation IDs |
| **GDPR** | Right-to-be-forgotten via `GdprRequest` service |

---

## 10. Data Flow Examples

### 10.1 Shopping Cart → Order Creation (Sync Flow)

```
HTTP POST /checkout/payment

  ↓ [Kestrel]

CheckoutController.PaymentStep()
  ↓
  IShoppingCartService.GetShoppingCartAsync(customer)
  ↓ [Repository]
  SELECT ShoppingCartItem WHERE CustomerId = @customerId
  
  ↓
  IOrderService.PlaceOrderAsync(customer, shoppingCart)
    ↓ Validate cart
    ↓ Calculate totals
    ↓ IPaymentService.ProcessPaymentAsync()
      ↓ IPaymentMethod.ProcessPaymentAsync() [Plugin]
      ↓ HTTP POST to PayPal /v2/checkout/orders
      ↓ Await response
    ↓ If approved:
    ↓ IOrderService.InsertOrderAsync(order)
    ↓ [Repository] INSERT into Order
    ↓ [Event] Publish EntityInsertedEvent<Order>
      ↓ [Consumer] SendOrderConfirmationEmailAsync
      ↓ [Event] Publish OrderPlacedEvent
      ↓ [Consumer] AwardRewardPointsAsync, NotifyAffiliateAsync
    ↓ IShoppingCartService.ClearShoppingCartAsync()
    ↓ [Repository] DELETE ShoppingCartItem
    ↓ [Event] Publish EntityDeletedEvent<ShoppingCartItem>

  ↓ [Response]

HTTP 200 / Order Confirmation Page
```

### 10.2 Bulk Product Import (File Processing)

```
HTTP POST /admin/product/importexcel (multipart/form-data)

  ↓ [Kestrel]

ProductController.ImportProductsFromXlsx(file)
  ↓
  IImportManager.ImportProductsFromXlsxAsync(stream)
    ↓ Parse XLSX file (ClosedXML)
    ↓ For each row in spreadsheet:
    ├─ Validate row data (FluentValidation)
    ├─ Map to ProductModel (Mapster)
    ├─ Resolve category/manufacturer by name
    ├─ Download images if configured (HTTP GET to remote URL)
    ├─ IProductService.InsertProductAsync(product)
    │  ↓ [Repository] INSERT into Product
    │  ↓ [Event] Publish EntityInsertedEvent<Product>
    │     ↓ [Consumer] UpdateProductSearchIndexAsync (Lucene)
    │     ↓ [Consumer] InvalidateProductCacheAsync
    ├─ For each tier price in row:
    │  └─ ITierPriceService.InsertTierPriceAsync(tierPrice)
    └─ Yield progress callback
  ↓ Return import summary (success count, error list)

  ↓ [Response]

HTTP 200 / Import Results Page
```

### 10.3 Scheduled Email Task (Background Job)

```
Scheduled Timer (60-second interval)

  ↓ [TaskScheduler]

QueuedMessagesSendTask.ExecuteAsync()
  ↓ HTTP GET /schedule/runtask?taskName=SendEmails
  
  ↓ [Kestrel]

ScheduleTaskController.RunTask(taskName)
  ↓
  IQueuedEmailService.GetQueuedEmailsAsync(pageIndex, pageSize)
  ↓ [Repository] SELECT QueuedEmail WHERE SentOnUtc IS NULL LIMIT 100
  ↓
  For each email:
    ├─ IEmailSender.SendEmailAsync(emailAccount, from, to, subject, body)
    │  ├─ MailKit SmtpClient.SendAsync(MimeMessage)
    │  └─ HTTP/SMTP to SMTP server (external)
    ├─ Update QueuedEmail.SentOnUtc = UtcNow
    ├─ [Event] Publish EmailSentEvent
    └─ Log success/failure to ActivityLog

  ↓ [Database] UPDATE QueuedEmail SET SentOnUtc = @now WHERE Id = @id

  ↓ [ScheduleTask] Update LastEndUtc, LastSuccessUtc

  ↓ [Response]

HTTP 200 (async task executed)
```

---

## 11. Current Limitations & Trade-offs

| Limitation | Impact | Mitigation |
|---|---|---|
| **Monolithic Deployment** | Single point of failure; can't scale services independently | Stateless design enables horizontal scaling via load balancing |
| **In-Memory Events** | No persistence; events lost on app restart | Plugin architecture allows event persistence if needed |
| **No Kafka/MQTT** | Not suitable for high-volume, asynchronous, cross-service workflows | Works well for typical e-commerce workloads with <1K concurrent users |
| **Synchronous HTTP Calls** | External API delays block requests (e.g., Avalara tax lookup) | Cache and timeout strategies; async patterns in .NET reduce thread pool exhaustion |
| **Single Database** | Multi-tenancy limited to logical `StoreId` isolation | Row-level security enforced at application layer, not database |
| **Plugin DLL Isolation** | Plugin crashes can crash main app | Plugin error handling, versioning, sandboxing (future enhancement) |
| **No Message Brokers** | Can't decouple order processing from email sending at scale | Scheduled task pattern provides loose coupling for typical workloads |

---

## 12. Deployment Topology

### 12.1 Single-Server Deployment (Most Common)

```
┌──────────────────────────────────────────┐
│  Physical/Virtual Server                 │
├──────────────────────────────────────────┤
│  OS: Windows Server / Linux               │
│  Runtime: .NET 10 Runtime                 │
├──────────────────────────────────────────┤
│  Kestrel (HTTP Server)                    │
│  ├─ Nop.Web (Monolithic Application)     │
│  │  ├─ ASP.NET Core MVC                  │
│  │  ├─ 38+ Services                      │
│  │  ├─ 60+ Admin Controllers              │
│  │  ├─ Plugin Manager                     │
│  │  └─ Event Publisher                    │
│  └─ [Port 80/443 HTTP(S)]                 │
├──────────────────────────────────────────┤
│  SQL Server 2019+ (on same or separate)   │
│  └─ nopCommerce Database                  │
├──────────────────────────────────────────┤
│  File System                              │
│  ├─ wwwroot/images/ (Pictures)            │
│  ├─ App_Data/ (Uploads, Config)           │
│  └─ Plugins/                              │
└──────────────────────────────────────────┘
```

### 12.2 High-Availability Deployment (Behind Load Balancer)

```
┌─────────────────────────────────────────────┐
│  Internet                                   │
│  HTTP(S) Traffic                            │
└────────────┬────────────────────────────────┘
             │
    ┌────────▼────────┐
    │  Load Balancer  │
    │  (Round Robin)  │
    └────────┬────────┘
             │
    ┌────────┴──────────────────┐
    │                           │
┌───▼────┐              ┌──────▼──┐
│Server 1│              │Server N  │
│Kestrel │              │Kestrel   │
│Port 80 │              │Port 80   │
└───┬────┘              └──────┬───┘
    │                         │
    └─────────────┬───────────┘
                  │
         ┌────────▼────────┐
         │  Shared SQL DB  │
         │  (Replication)  │
         └─────────────────┘
         
    ┌────────────────────┐
    │  Shared File Store │
    │  (NAS / S3 / Azure)│
    └────────────────────┘
```

**Considerations**:
- Stateless design: Each server can handle any request
- Session state: Use distributed cache (Redis) for session affinity (if needed)
- File uploads: Store on shared NAS or cloud storage (Azure Blob, S3)
- Database: Single write-master or managed cloud database (Azure SQL, AWS RDS)
- Scheduled tasks: Only one server should run tasks (task lock via database)

---

## 13. Summary: Key Takeaways

| Aspect | Summary |
|---|---|
| **Architecture** | Monolithic ASP.NET Core MVC with plugin extensibility |
| **Communication** | Synchronous in-process (no microservices, no Kafka/MQTT) |
| **Events** | In-memory pub-sub; synchronous execution, async handlers |
| **Database** | Multi-provider (SQL Server/MySQL/PostgreSQL); 50+ tables; logical multi-store isolation |
| **Services** | 38+ business logic namespaces; repository pattern with caching |
| **File Processing** | Export/import (XML, XLSX), media handling, scheduled jobs via HTTP |
| **External APIs** | PayPal, UPS, Avalara, OpenAI, ECB, Brevo, Twilio, etc. (plugin-based) |
| **Scalability** | Horizontal via stateless design; vertical limited by monolithic deployment |
| **Deployment** | Single Kestrel process; Docker support; IIS compatibility |
| **Development** | .NET 10, C# 13, async/await throughout, OWASP-compliant |

---

**Document Version**: 1.0  
**Last Reviewed**: August 13, 2026  
**Next Review**: As-needed (architecture changes)
