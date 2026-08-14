---
inclusion: always
---

# Database Standards

## Multi-Provider Architecture

nopCommerce supports multiple database providers via **linq2db 6.2.1** (lightweight ORM). The system abstracts provider differences through:

- **SQL Server 2019+** (primary provider)
- **MySQL 5.7+**
- **PostgreSQL 12+**
- **SQLite** (testing only)

All queries must use LINQ-to-database syntax. No string-concatenated SQL or provider-specific raw queries unless absolutely necessary with proper parameterization.

## Repository Pattern

### Generic Repository Interface
All data access flows through `IRepository<T>` (implemented in `Nop.Data/EntityRepository.cs`):

```csharp
IRepository<Product> _repo = // injected
var product = await _repo.GetByIdAsync(id);
var products = await _repo.GetAllAsync(query => query
    .Where(p => p.Active)
    .OrderBy(p => p.Name));
```

**Key Methods**:
- `GetByIdAsync(id)` - Supports optional cache key parameter
- `GetAllAsync(query)` - Accepts LINQ predicate
- `InsertAsync(entity)` - Single insert
- `InsertAsync(entities)` - Bulk insert
- `UpdateAsync(entity)` - Single update
- `DeleteAsync(entity)` - Single delete

### Cache Integration
Repository queries support integrated caching:
- Pass `getCacheKey` parameter to enable result caching
- Cache is invalidated automatically on insert/update/delete
- Multi-layer cache support (in-process + optional distributed Redis)

## Entity Design

### Base Entity
All entities inherit from `BaseEntity` (Nop.Core/BaseEntity.cs):

```csharp
public class Product : BaseEntity
{
    public string Name { get; set; }
    public bool Active { get; set; }
    // linq2db will map this to database
}
```

**Conventions**:
- Primary key is `Id` (int)
- No explicit column attributes required for standard properties
- Use nullable reference types (`string?`) to indicate optional columns
- Store-scoped data includes `StoreId` column

### Relationships
- Foreign keys: Use navigation properties with type-safe relationships
- No circular entity references
- Use lazy loading for related collections via `ICollectionLoader` if needed

## Migration Management

### FluentMigrator 8.0.1
Database schema changes via `Nop.Data/Migrations/`:

**Upgrade Path Naming**:
```
UpgradeTo440Migration.cs
UpgradeTo500Migration.cs
UpgradeTo510Migration.cs
```

**Migration Convention**:
```csharp
[NopMigration("2024/01/01 00:00:00", "My feature table", MigrationVersionRange.All)]
public class MyFeatureMigration : Migration
{
    public override void Up()
    {
        Create.Table("MyFeature")
            .WithColumn("Id").AsInt32().PrimaryKey().Identity()
            .WithColumn("Name").AsString(255).NotNullable()
            .WithColumn("Active").AsBoolean().NotNullable().WithDefaultValue(true);
    }
    
    public override void Down()
    {
        Delete.Table("MyFeature");
    }
}
```

**Rules**:
- Every schema change requires a migration
- Migrations are versioned by date and description
- Use `MigrationVersionRange.All` to apply to all supported versions
- Prefix with `Upgrade` for version-specific changes

## Multi-Store & Multi-Tenant

### Store Isolation
Most tables include `StoreId` column for logical isolation:

```csharp
var products = await _repo.GetAllAsync(query => query
    .Where(p => p.StoreId == _storeContext.GetCurrentStore().Id));
```

**Global (Shared) Data** (no `StoreId`):
- Countries, languages, currencies (configured globally, shared across stores)
- Customers (shared, but orders/cart are store-scoped)

### Configuration
Store-specific settings via `ISetting` interface:
- Load settings: `await _settingService.LoadSettingAsync<MySettings>(storeId)`
- Settings stored in database with `StoreId`

## Connection String Management

### DataSettingsManager
Connection strings managed through `Nop.Data/DataSettingsManager.cs`:

- Read from `appsettings.json` or `appSettings.json` in `App_Data/`
- Supports encrypted connection strings
- Never hardcode connection strings in code
- Use environment-specific configurations:
  - Development: `appsettings.Development.json`
  - Production: Environment variables or Azure Key Vault

## Query Best Practices

### LINQ-Only Queries
```csharp
// ✓ Good: Type-safe LINQ
var active = await _repo.GetAllAsync(q => q
    .Where(p => p.Active && p.Price > 100)
    .OrderByDescending(p => p.CreatedOnUtc)
    .Take(50));

// ✗ Bad: String concatenation (SQL injection risk)
var sql = "SELECT * FROM Product WHERE Price > " + userInput;
```

### Async All The Way
All I/O operations must be asynchronous:

```csharp
// ✓ Good
var product = await _repo.GetByIdAsync(id);

// ✗ Bad
var product = _repo.GetByIdAsync(id).Result; // Deadlock risk
```

### Pagination
Use `IPagedList<T>` for efficient pagination:

```csharp
var paged = await _repo.GetAllPagedAsync(
    query => query.Where(p => p.Active),
    pageIndex: 0,
    pageSize: 20);

// Results
var totalRecords = paged.TotalCount;
var items = paged.ToList();
```

## Testing

### Test Database
Tests use **SQLite in-memory** database:
- Fast test execution
- Automatic schema creation via migrations
- Shared through `BaseNopTest` base class
- No real database required for unit/integration tests

### Sample Data
`BaseNopTest` provides pre-populated sample data for consistent testing scenarios.

## Security

### Parameterized Queries
linq2db automatically parameterizes all LINQ queries:

```csharp
// Parameters are automatically extracted and sent separately to database
var product = await _repo.GetAllAsync(q => q
    .Where(p => p.Name == userInput)); // Safe: parameterized
```

### No Raw SQL Without Parameterization
If raw SQL is absolutely necessary:

```csharp
// Use parameters, never string concatenation
var sql = "SELECT * FROM Product WHERE Name = @name";
var result = await _repo.ExecuteAsync(sql, new { name = userInput });
```

## Performance Considerations

### Bulk Operations
Use bulk insert/update/delete for large datasets:

```csharp
await _repo.InsertAsync(manyProducts); // Optimized bulk operation
```

### Query Optimization
- Include only required columns via `.Select()`
- Use `.Take()` to limit result sets
- Leverage database indexes on frequently filtered columns
- Avoid N+1 queries; eager-load related data when needed

### Caching Strategy
- Cache read-heavy, infrequently-updated data (countries, currencies, permissions)
- Set appropriate cache expiration based on data volatility
- Invalidate cache on inserts/updates/deletes via repository
