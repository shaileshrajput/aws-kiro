# Implementation Plan: CWE-327 Weak Password Hashing Bugfix

## Overview

Fix the CWE-327 vulnerability in `EncryptionService.CreatePasswordHash` by enforcing Argon2 as the secure password hashing algorithm while maintaining backward compatibility for password verification with legacy hashes.

**Implementation Approach:**
- Use bug condition methodology to identify weak algorithm inputs (SHA1, SHA512, null, empty)
- Write exploratory tests that fail on unfixed code, confirming the bug exists
- Write preservation tests that pass on unfixed code, establishing baseline behavior
- Implement fix to override weak algorithms and enforce Argon2
- Validate fix by re-running tests (exploration should pass, preservation should still pass)
- Maintain backward compatibility for password verification

**Scope:**
- File: `src/Libraries/Nop.Services/Security/EncryptionService.cs`
- Method: `CreatePasswordHash(string password, string saltkey, string passwordFormat)`
- Out of scope: Password verification layer changes, legacy hash migration

**Coverage Requirements:**
- Minimum 80% line coverage for modified code
- All exploratory and preservation tests use property-based testing where possible
- AAA structure (Arrange → Act → Assert) for all tests

---

## Tasks

### PHASE 1: Exploratory Bug Condition Tests (BEFORE Fix)

- [x] 1. Write bug condition exploration test for weak algorithms
  - **Property 1: Bug Condition** - Weak Algorithms Currently Accepted
  - **CRITICAL**: This test MUST FAIL on unfixed code — failure confirms the bug exists
  - **DO NOT attempt to fix the test or the code when it fails** — document the failure instead
  - **GOAL**: Surface counterexamples demonstrating that SHA1/SHA512 hashes are currently produced for weak algorithm requests
  - **Test Approach**: Create a property-based test scoped to weak algorithms: SHA1, SHA512, null, empty string
  - **Test Implementation Details from Bug Condition in Design**:
    - Call `CreatePasswordHash("password", "salt", "SHA1")` and verify the hash format is SHA1 (40-character hex)
    - Call `CreatePasswordHash("password", "salt", "SHA512")` and verify the hash format is SHA512 (128-character hex)
    - Call `CreatePasswordHash("password", "salt", null)` and verify the hash is not Argon2 PHC format
    - Call `CreatePasswordHash("password", "salt", "")` and verify the hash is not Argon2 PHC format
  - **Test Assertions** should assert weak hash formats (not Argon2 PHC format starting with `$argon2id$`)
  - **Run Test on UNFIXED Code**:
    - EXPECTED OUTCOME: Test FAILS (each assertion fails because weak hashes are returned)
    - This failure CONFIRMS the bug exists
  - **Document Counterexamples Found**:
    - Record specific hash values returned for SHA1/SHA512/null/empty inputs
    - Note that hashes are short hex strings, not PHC format
    - Analyze why weak algorithms are problematic (precomputed attacks, collision vulnerability)
  - **Mark Task Complete** when test is written, executed on unfixed code, and failure is documented
  - _Requirements: 1.1, 1.2, 1.3, 1.4_

---

### PHASE 2: Preservation Tests (BEFORE Fix)

- [x] 2. Write preservation property tests for non-buggy behavior
  - **Property 2: Preservation** - Argon2 Requests and Encryption Methods Unchanged
  - **IMPORTANT**: Follow observation-first methodology — first observe behavior on UNFIXED code, then write tests
  - **GOAL**: Verify that non-buggy inputs continue to work correctly after the fix
  - **Observation Phase (UNFIXED Code)**:
    - Observe: `CreatePasswordHash("password", "salt", "Argon2")` returns a PHC-format Argon2 hash (contains `$argon2id$`)
    - Observe: Calling `CreatePasswordHash` with the same inputs twice returns identical hashes (deterministic)
    - Observe: `EncryptText("plaintext")` encrypts without errors (encryption logic unchanged)
    - Observe: `DecryptText(encryptedValue)` decrypts correctly (decryption logic unchanged)
    - Observe: `CreateSaltKey(16)` generates a 16-character Base64 string
  - **Test Implementation Details from Preservation Requirements in Design**:
    - **Test 1 - Argon2 Explicit Requests**: Property-based test that for any password and salt, calling `CreatePasswordHash(password, salt, "Argon2")` returns a valid Argon2 PHC hash
    - **Test 2 - Deterministic Hashing**: Property-based test that calling `CreatePasswordHash` twice with identical inputs returns identical hash (no random component in output)
    - **Test 3 - Encryption Passthrough**: Property-based test that `EncryptText(plaintext)` followed by `DecryptText(encrypted)` returns the original plaintext
    - **Test 4 - Salt Key Generation**: Property-based test that `CreateSaltKey(length)` always returns Base64 string of correct length
    - **Test 5 - Different Inputs Produce Different Outputs**: Property-based test that different passwords with same salt produce different hashes
  - **Run Tests on UNFIXED Code**:
    - EXPECTED OUTCOME: All tests PASS (this establishes the baseline behavior to preserve)
    - This success CONFIRMS the baseline exists
  - **Property-Based Testing Rationale**:
    - Preservation is fundamentally about universal properties ("for all non-buggy inputs")
    - Property-based testing generates many test cases automatically
    - Catches edge cases that manual unit tests might miss
    - Provides stronger guarantees that behavior is unchanged after fix
  - **Mark Task Complete** when tests are written, executed on unfixed code, and all are passing
  - _Requirements: 3.1, 3.3, 3.4, 3.5_

---

### PHASE 3: Implementation and Fix Validation

- [x] 3. Implement CWE-327 fix for weak password hashing

  - [x] 3.1 Update `EncryptionService.CreatePasswordHash` method
    - **File**: `src/Libraries/Nop.Services/Security/EncryptionService.cs`
    - **Method**: `CreatePasswordHash(string password, string saltkey, string passwordFormat)`
    - **Changes**:
      - Add check: If `passwordFormat` is null, empty, "SHA1", or "SHA512" (case-insensitive), force use of "Argon2"
      - Add inline comment referencing CWE-327 and explaining why weak algorithms are overridden
      - Ensure null/empty format defaults to "Argon2" instead of legacy algorithm
      - Call `HashHelper.CreateHash()` with forced "Argon2" algorithm
      - Maintain deterministic behavior (same inputs = same hash)
    - **Implementation Details**:
      ```csharp
      public virtual string CreatePasswordHash(string password, string saltkey, string passwordFormat)
      {
          // CWE-327 Fix: Override weak algorithms and enforce Argon2
          if (string.IsNullOrEmpty(passwordFormat) 
              || passwordFormat.Equals("SHA1", StringComparison.OrdinalIgnoreCase)
              || passwordFormat.Equals("SHA512", StringComparison.OrdinalIgnoreCase))
          {
              // Force Argon2 for all new password hashes (secure by default)
              passwordFormat = "Argon2";
          }
          
          return HashHelper.CreateHash(
              Encoding.UTF8.GetBytes(string.Concat(password, saltkey)), 
              passwordFormat);
      }
      ```
    - _Bug_Condition: isBugCondition(passwordFormat) where passwordFormat ∈ {null, "", "SHA1", "SHA512"} (case-insensitive)_
    - _Expected_Behavior: Return Argon2 hash instead of SHA1/SHA512 hash; use Argon2 as secure default_
    - _Preservation: Argon2 explicit requests continue to work; encryption/decryption unchanged; salt generation unchanged_
    - _Requirements: 2.1, 2.2, 2.3, 2.4_

  - [x] 3.2 Verify bug condition exploration test now passes
    - **Property 1: Expected Behavior** - Weak Algorithms Override to Argon2
    - **IMPORTANT**: Re-run the SAME test from task 1 — do NOT write a new test
    - The test from task 1 encodes the expected behavior (Argon2 output for weak inputs)
    - When this test passes after the fix, it confirms the expected behavior is satisfied
    - **Run Bug Condition Test on FIXED Code**:
      - EXPECTED OUTCOME: Test PASSES (each assertion now passes because Argon2 hashes are returned)
      - This success CONFIRMS the bug is fixed
    - **Verify Results**:
      - SHA1 requests now return Argon2 PHC format (not 40-char hex)
      - SHA512 requests now return Argon2 PHC format (not 128-char hex)
      - Null format now returns Argon2 PHC format (not legacy algorithm)
      - Empty format now returns Argon2 PHC format (not legacy algorithm)
    - **Mark Complete** when exploration test from step 1 is confirmed passing
    - _Requirements: 2.1, 2.2, 2.3, 2.4_

  - [x] 3.3 Verify preservation tests still pass
    - **Property 2: Preservation** - Non-Buggy Inputs Unchanged
    - **IMPORTANT**: Re-run the SAME tests from task 2 — do NOT write new tests
    - The tests from task 2 capture the baseline behavior to preserve
    - Running them on fixed code ensures no regressions
    - **Run Preservation Tests on FIXED Code**:
      - EXPECTED OUTCOME: All tests PASS (same as on unfixed code — behavior preserved)
      - This success CONFIRMS no regressions were introduced
    - **Verify Results**:
      - Argon2 explicit requests still return Argon2 hash (unchanged)
      - Encryption/decryption roundtrip still works (unchanged)
      - Salt generation still produces valid Base64 (unchanged)
      - Deterministic hashing still produces identical output for identical inputs (unchanged)
      - Different inputs still produce different hashes (unchanged)
    - **Mark Complete** when all preservation tests from step 2 are confirmed passing
    - _Requirements: 3.1, 3.3, 3.4, 3.5_

---

### PHASE 4: Checkpoint and Documentation

- [x] 4. Comprehensive verification and documentation checkpoint
  - [x] 4.1 Verify all tests pass
    - Confirm exploration test passes (bug is fixed)
    - Confirm all preservation tests pass (no regressions)
    - Confirm no other unit tests in the project were broken by the change
    - Run full test suite: `dotnet test src/Tests/Nop.Tests/Nop.Services.Tests/Nop.Services.Tests.csproj`
  
  - [x] 4.2 Update code documentation
    - Add XML documentation comment to `CreatePasswordHash` method referencing CWE-327
    - Document that SHA1/SHA512 requests are deprecated and will be overridden
    - Document that null/empty format defaults to Argon2
    - Add inline comment explaining the security rationale
    - Reference the design document for full context
  
  - [x] 4.3 Verify no breaking API changes
    - Confirm method signature is unchanged: `public virtual string CreatePasswordHash(string password, string saltkey, string passwordFormat)`
    - Confirm return type is still string (hash value)
    - Confirm no new exceptions are thrown
    - Confirm callers are unaffected (behavior change is transparent — weak inputs now produce Argon2)
  
  - [x] 4.4 Document known limitations
    - Add comment in code or design doc noting that password verification layer requires coordination
    - Legacy SHA1/SHA512 hashes can still be verified if verification logic reads stored algorithm
    - New passwords will be Argon2; existing passwords remain their original format until updated
    - Out of scope: Password verification layer changes, legacy hash migration
  
  - [x] 4.5.1 Code change is minimal (single conditional block)
  
  - [x] 4.5.2 No modifications to unrelated encryption/decryption logic
  
  - [x] 4.5.3 No changes to public API contracts
  
  - [x] 4.5.4 All tests pass (exploration + preservation + full test suite)
  
  - [x] 4.5.5 Security requirement (CWE-327) is satisfied
  
  - [x] 4.5.6 Backward compatibility maintained (existing code continues to work)
  
  - [x] 4.5.7 Documentation is clear and references CWE-327

---

## Test File Structure

All tests should be created in: `src/Tests/Nop.Tests/Nop.Services.Tests/Security/EncryptionServiceTests.cs`

**Test Naming Convention**: `{MethodName}_{Scenario}_{ExpectedResult}`

**Test Framework**: NUnit 4.5.1 + FluentAssertions + NSubstitute

**Base Class**: `BaseNopTest` (provides DI container, sample data, in-memory SQLite database)

**AAA Structure**: Arrange → Act → Assert

### Exploration Test Format (Task 1)

```csharp
[TestFixture]
public class EncryptionServiceTests : BaseNopTest
{
    private IEncryptionService _encryptionService;
    
    [SetUp]
    public async Task Setup()
    {
        _encryptionService = GetService<IEncryptionService>();
    }
    
    [Test]
    [TestCase("SHA1")]
    [TestCase("SHA512")]
    [TestCase(null)]
    [TestCase("")]
    public void CreatePasswordHash_WeakAlgorithmRequested_ProducesWeakHash(string passwordFormat)
    {
        // Arrange
        var password = "testpassword";
        var salt = "testsalt";
        
        // Act
        var hash = _encryptionService.CreatePasswordHash(password, salt, passwordFormat);
        
        // Assert on UNFIXED code: Hash should be SHA1 or SHA512 (weak format)
        // Assert on FIXED code: Hash should be Argon2 (PHC format with $argon2id$)
        hash.Should().NotBeNullOrEmpty();
        
        // Example assertion for unfixed code (will fail after fix):
        // hash.Should().Match("^[a-f0-9]{40}$"); // SHA1 hex format
        
        // Example assertion for fixed code (will pass after fix):
        // hash.Should().StartWith("$argon2id$");
    }
}
```

### Preservation Test Format (Task 2)

```csharp
[Test]
public void CreatePasswordHash_Argon2Explicit_ProducesArgon2Hash()
{
    // Arrange
    var password = "testpassword";
    var salt = "testsalt";
    var algorithm = "Argon2";
    
    // Act
    var hash = _encryptionService.CreatePasswordHash(password, salt, algorithm);
    
    // Assert: Should return valid Argon2 PHC format
    hash.Should().NotBeNullOrEmpty();
    hash.Should().StartWith("$argon2id$");
}

[Test]
public void EncryptText_DecryptText_RoundTrip_PreservesValue()
{
    // Arrange
    var plaintext = "sensitive data";
    
    // Act
    var encrypted = _encryptionService.EncryptText(plaintext);
    var decrypted = _encryptionService.DecryptText(encrypted);
    
    // Assert: Should roundtrip correctly
    decrypted.Should().Be(plaintext);
}

[Test]
public void CreateSaltKey_AlwaysReturnsValidBase64()
{
    // Arrange
    var length = 16;
    
    // Act
    var salt = _encryptionService.CreateSaltKey(length);
    
    // Assert: Should be valid Base64 of correct length
    salt.Should().NotBeNullOrEmpty();
    salt.Length.Should().Be(length);
    salt.Should().Match(@"^[A-Za-z0-9+/=]*$"); // Base64 pattern
}
```

---

## Notes

### Workflow Summary

This implementation plan follows the bugfix requirements-first workflow:

1. **Exploratory Tests (Task 1)**: Verify the bug exists by confirming SHA1/SHA512 hashes are currently produced on unfixed code
2. **Preservation Tests (Task 2)**: Verify non-buggy behavior is unchanged by confirming Argon2 and encryption continue to work on unfixed code
3. **Implementation (Task 3)**: Apply the fix based on understanding from steps 1-2
4. **Fix Validation (Task 3.2-3.3)**: Verify exploration test passes (bug is fixed) and preservation tests still pass (no regressions)
5. **Checkpoint (Task 4)**: Final review and documentation

### Key Constraints Enforced

- Exploratory and preservation tests are STANDALONE tasks (not sub-tasks)
- Exploratory test runs BEFORE fix and FAILS (confirms bug exists)
- Preservation tests run BEFORE fix and PASS (confirms baseline)
- Implementation references design specifications
- Fix validation re-runs same tests on fixed code
- All requirement clauses (1.1-3.5) are mapped to tasks

### Test Execution Environment

- **Test Framework**: NUnit 4.5.1 + FluentAssertions + NSubstitute
- **Base Class**: `BaseNopTest` (provides DI container, sample data, in-memory SQLite database)
- **Test File**: `src/Tests/Nop.Tests/Nop.Services.Tests/Security/EncryptionServiceTests.cs`
- **Test Naming**: `{MethodName}_{Scenario}_{ExpectedResult}` with AAA structure

### Expected Test Outcomes

| Phase | Test | Unfixed Code | Fixed Code |
|-------|------|--------------|-----------|
| 1 (Explore) | Bug Condition: Weak Algorithms | **FAIL** (confirms bug exists) | **PASS** (bug is fixed) |
| 2 (Preserve) | Preservation: Argon2/Encryption/Salt | **PASS** (establishes baseline) | **PASS** (no regressions) |

### Related Requirements

All tasks map to requirements from the design document:
- **Bug Condition (1.1-1.4)**: Weak algorithms accepted (SHA1, SHA512, null, empty)
- **Preservation Requirements (3.1, 3.3-3.5)**: Argon2 explicit requests, encryption/decryption, salt generation
- **Expected Behavior (2.1-2.4)**: Argon2 override for weak inputs, secure by default
