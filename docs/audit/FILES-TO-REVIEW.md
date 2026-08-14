# Files Requiring Security Review & Remediation

## CRITICAL Priority (Immediate Action Required)

### 1. `src/Directory.Build.props`
**Issues**: CWE-1104 - NuGet vulnerability warnings disabled  
**Lines**: All (short file)  
**Action**: Remove `<NoWarn>NU1901;NU1902;NU1903;NU1904</NoWarn>`  
**Impact**: Supply chain attack vector; dependencies with known CVEs pass CI/CD

### 2. `src/Libraries/Nop.Services/Media/PictureService.cs`
**Issues**: CWE-434, CWE-427 - Insufficient file upload validation  
**Critical Lines**: ~813-857  
**Methods to Fix**:
- `InsertPictureAsync(IFormFile formFile, ...)`
- `ValidatePictureAsync(byte[] pictureBinary, ...)`

**Add New Method**:
- `ValidateFileMagicBytes(byte[] fileBytes, string fileExtension)`

**Action**: Add magic byte validation before file processing  
**Impact**: Remote code execution via polyglot files or SVG injection

### 3. `src/Libraries/Nop.Services/Customers/CustomerRegistrationService.cs`
**Issues**: CWE-208, CWE-521 - Timing attack in password comparison  
**Critical Lines**: ~100-122  
**Method to Fix**:
- `PasswordsMatch(CustomerPassword customerPassword, string enteredPassword)`
- `ValidateCustomerAsync(string usernameOrEmail, string password)`

**Current Code**:
```csharp
return customerPassword.Password.Equals(savedPassword);  // ✗ VULNERABLE
```

**Fix**:
```csharp
return CryptographicOperations.FixedTimeEquals(
    Encoding.UTF8.GetBytes(customerPassword.Password ?? string.Empty),
    Encoding.UTF8.GetBytes(savedPassword));
```

**Add**: Rate limiting check before password comparison  
**Impact**: Admin account compromise via timing attacks or brute force

### 4. `src/Libraries/Nop.Services/Catalog/ProductAttributeParser.cs`
**Issues**: CWE-611 - XXE vulnerability in XML parsing  
**Action**: Add `SafeParseAttributeXml()` method with XXE protection  
**Add New Method**:
```csharp
protected virtual XDocument SafeParseAttributeXml(string xmlContent)
{
    var settings = new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersFromExternalSource = 0,
        IgnoreWhitespace = true,
        IgnoreComments = true
    };
    
    using var reader = XmlReader.Create(new StringReader(xmlContent), settings);
    return XDocument.Load(reader);
}
```

**Impact**: Arbitrary file read, SSRF, DoS, credential exposure

### 5. `src/Libraries/Nop.Services/Orders/OrderProcessingService.cs`
**Issues**: CWE-440, CWE-327 - Unencrypted payment data  
**Critical Method**: `GetPaymentRequestAsync(int customerId, int storeId)`

**Current Code**:
```csharp
return string.IsNullOrEmpty(json) ? null : 
    JsonConvert.DeserializeObject<ProcessPaymentRequest>(json);  // ✗ PLAINTEXT
```

**Fix**:
```csharp
var decryptedJson = _encryptionService.DecryptText(json);
return JsonConvert.DeserializeObject<ProcessPaymentRequest>(decryptedJson);
```

**Also Add**: Data retention policy (TTL), audit logging  
**Impact**: PCI DSS non-compliance, full payment data exposure on database breach

---

## HIGH Priority (Within 2 Weeks)

### 6. `src/Presentation/Nop.Web.Framework/Infrastructure/Extensions/ApplicationBuilderExtensions.cs`
**Issues**: CWE-200 - Information disclosure in error handling  
**Critical Lines**: ~73-110  
**Method**: `UseNopExceptionHandler(this IApplicationBuilder application)`

**Current Pattern**:
```csharp
if (useDetailedExceptionPage)
    application.UseDeveloperExceptionPage();  // ✗ Shows stack traces in prod
```

**Fix**: Only show detailed errors in Development environment  
**Impact**: Stack trace disclosure, schema hints, configuration leakage

### 7. `src/Presentation/Nop.Web/Areas/Admin/Controllers/PictureController.cs`
**Issues**: CWE-352 - CSRF token bypass, missing authorization  
**Critical Lines**: ~27-28  
**Method**: `AsyncUpload()`

**Current Code**:
```csharp
[IgnoreAntiforgeryToken]  // ✗ CSRF disabled
//if (!await _permissionService.Authorize(...))  // ✗ Auth check commented out
```

**Fix**:
```csharp
[ValidateAntiForgeryToken]  // Restore CSRF
public virtual async Task<IActionResult> AsyncUpload()
{
    if (!await _permissionService.AuthorizeAsync(StandardPermission.UploadPictures))
        return Json(new { success = false, error = "Unauthorized" });
    // ...
}
```

**Impact**: Admin account CSRF, combined with file upload RCE

### 8. All Admin Controllers (Catalog, Orders, Customers, Products, etc.)
**Issues**: CWE-862 - Missing per-resource authorization checks  
**Location**: `src/Presentation/Nop.Web/Areas/Admin/Controllers/*.cs`

**Pattern to Add**:
```csharp
protected virtual async Task<bool> HasAccessToProductAsync(Product product)
{
    var currentVendor = await _workContext.GetCurrentVendorAsync();
    if (currentVendor == null) return true;
    return product.VendorId == currentVendor.Id;
}

[CheckPermission(StandardPermission.Catalog.PRODUCTS_EDIT)]
public virtual async Task<IActionResult> Edit(int id)
{
    var product = await _productService.GetProductByIdAsync(id);
    if (!await HasAccessToProductAsync(product))
        return AccessDenied();  // Add this check
    // ...
}
```

**Impact**: Vendor/multi-store privilege escalation, data integrity violation

### 9. `src/Presentation/Nop.Web/Areas/Admin/Controllers/ElFinderController.cs`
**Issues**: CWE-434, CWE-427 - Insecure file upload via ElFinder  
**Action**: 
1. Update `elFinder.NetCore` package to latest
2. Configure strict restrictions:

**Fix**:
```csharp
var driver = new FileSystemDriver(new ElFinderOptions
{
    Root = new RootVolume(rootPath)
    {
        AllowedExtensions = new[] { "jpg", "jpeg", "png", "gif", "pdf", "doc", "docx" },
        DisabledCommands = new[] { "rm", "rmdir", "mkdir", "mkfile", "copy", "cut", "paste" },
        MaxUploadSize = 2097152  // 2MB
    }
});
```

**Impact**: Remote code execution via file upload bypass

### 10. `src/Libraries/Nop.Services/Logging/Logger.cs`
**Issues**: CWE-532 - Sensitive data in logs  
**Action**: Implement log sanitization

**Add Method**:
```csharp
protected string SanitizeLogMessage(string message)
{
    message = Regex.Replace(message, @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b", "[EMAIL]");
    message = Regex.Replace(message, @"\b\d{4}[\s-]?\d{4}[\s-]?\d{4}[\s-]?\d{4}\b", "[CC]");
    message = Regex.Replace(message, @"(sk_live|pk_live|api_key)[\s]*=[\s]*[a-zA-Z0-9_]+", "[APIKEY]");
    return message;
}

public async Task ErrorAsync(string message, Exception exception, Customer customer = null)
{
    var sanitized = SanitizeLogMessage(message);
    // ... log sanitized version ...
}
```

**Impact**: PII and payment data leakage in logs

---

## MEDIUM Priority (Within 1 Month)

### 11. `src/Libraries/Nop.Services/Security/EncryptionService.cs`
**Issues**: CWE-327 - Weak password hashing algorithms  
**Action**: Deprecate SHA1/SHA512; migrate to Argon2

**Update Method**:
```csharp
public string CreatePasswordHash(string password, string salt, string format)
{
    switch (format)
    {
        case "Argon2id":
            var hasher = new PasswordHasher<IdentityUser>();
            return hasher.HashPassword(new IdentityUser(), password);
        
        // Deprecate SHA1, SHA512
    }
}
```

**Impact**: Password compromise via fast hashing algorithms

### 12. `src/Libraries/Nop.Services/Authentication/AuthenticationService.cs`
**Issues**: CWE-384 - Session fixation vulnerability  
**Method**: `SignInCustomerAsync(Customer customer, ...)`

**Fix**:
```csharp
public virtual async Task<IActionResult> SignInCustomerAsync(Customer customer, string returnUrl, bool isPersist = false)
{
    var httpContext = HttpContextAccessor.HttpContext;
    httpContext.Session.Clear();  // Regenerate session
    
    await _authenticationService.SignInAsync(customer, isPersist);
}
```

**Impact**: Session hijacking; attacker gains access to victim account

### 13. All HttpClient Configurations
**Issues**: CWE-295 - Improper SSL/TLS certificate validation  
**Location**: Services using external APIs

**Fix**: Configure certificate validation:
```csharp
services.AddHttpClient<IPaymentHttpClient>()
    .ConfigurePrimaryHttpMessageHandler(() =>
    {
        var handler = new HttpClientHandler();
        handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) =>
            errors == SslPolicyErrors.None && chain?.ChainStatus.All(x => x.Status == X509ChainStatusFlags.NoError) == true;
        return handler;
    });
```

**Impact**: MITM attacks on payment/shipping API calls

### 14. `src/Libraries/Nop.Services/Media/DownloadService.cs`
**Issues**: CWE-434 - Download content-type bypass  
**Method**: `GetDownloadByIdAsync(int downloadId)`

**Add Validation**:
```csharp
protected bool IsValidContentType(string filename, string contentType)
{
    var extension = Path.GetExtension(filename).ToLowerInvariant();
    var validTypes = new Dictionary<string, List<string>>
    {
        [".pdf"] = new[] { "application/pdf" },
        // ...
    };
    return validTypes.TryGetValue(extension, out var types) && types.Contains(contentType);
}
```

**Impact**: Malware distribution via misnamed files

### 15. Multi-Store Query Patterns Throughout Codebase
**Issues**: CWE-863 - Multi-store authorization gaps  
**Scope**: All repository and service queries

**Add Consistent Pattern**:
```csharp
var currentStore = await _storeContext.GetCurrentStoreAsync();
var query = _repository.GetAllAsync(q => q
    .Where(x => x.StoreId == currentStore.Id)  // Add StoreId check
);
```

**Impact**: Cross-store data visibility vulnerability

---

## LOW Priority (Ongoing)

### 16. Webhook Signature Validation
**Files**: Payment processor webhook handlers  
**Issues**: CWE-345 - Missing webhook signature validation  

### 17. API Response DTOs
**Location**: `src/Presentation/Nop.Web/Areas/Admin/Models/`  
**Issues**: CWE-200 - Unnecessary fields exposing system details

### 18. User-Generated Content Output
**Files**: Razor views with user content  
**Issues**: CWE-79 - Potential stored XSS  
**Check**: All `@Html.Raw()` should be `@Html.Encode()` for user input

---

## Review Checklist

- [ ] CRITICAL items reviewed and prioritized
- [ ] HIGH items assigned to development team
- [ ] MEDIUM items scheduled for next sprint
- [ ] LOW items added to backlog
- [ ] Security tests added to CI/CD pipeline
- [ ] Code review guidelines updated
- [ ] Team training on findings completed
- [ ] Compliance impact assessed
- [ ] Remediation plan documented
- [ ] Follow-up review scheduled

---

## Quick Links to Security Standards

- Workspace security standards: `.kiro/steering/` directory
- Testing requirements: `testing-standards` rule
- Backend guidelines: `csharp-backend` rule
- Frontend guidelines: `cshtml-frontend` rule
- Database standards: `database-standards` rule

---

**Last Updated**: August 13, 2026  
**Review Status**: Complete - 22 findings documented  
**Next Action**: Executive sign-off on remediation timeline
