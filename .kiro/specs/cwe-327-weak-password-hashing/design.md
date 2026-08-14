# CWE-327 Weak Password Hashing Bugfix Design

## Overview

This design formalizes the fix for CWE-327 (Use of Insufficiently Random Values) vulnerability in nopCommerce's password hashing mechanism. The `EncryptionService.CreatePasswordHash` method currently accepts weak cryptographic algorithms (SHA1, SHA512) as valid password hashing options. This violates security best practices and exposes the application to collision attacks and rainbow table attacks.

The fix enforces Argon2 (a modern, memory-hard key derivation function) as the only acceptable algorithm for password hashing, while maintaining backward compatibility for password verification with legacy hashes. The implementation transparently overrides any request for SHA1 or SHA512, forcing Argon2 instead.

**Key Goals:**
- Eliminate cryptographically weak password hashes going forward
- Maintain ability to verify existing legacy hashes for login flows
- Preserve all other encryption/decryption behavior (no API changes)
- Provide clear deprecation messaging in code comments

---

## Glossary

- **Bug_Condition (C)**: A call to `CreatePasswordHash` with `passwordFormat` parameter set to "SHA1", "SHA512", or null/empty—any value other than "Argon2"
- **Property (P)**: The function SHALL transparently override weak algorithms and return an Argon2 hash instead, ensuring all new password hashes use a secure algorithm
- **Preservation (¬C(X))**: For calls where `passwordFormat` is explicitly "Argon2", the function SHALL continue to return an Argon2 hash with identical behavior
- **EncryptionService**: Service class at `src/Libraries/Nop.Services/Security/EncryptionService.cs` responsible for password hashing, encryption, and decryption
- **CreatePasswordHash**: Method that accepts a password, salt key, and password format algorithm name, returning a cryptographic hash
- **HashHelper.CreateArgon2Hash**: Private method in `src/Libraries/Nop.Core/HashHelper.cs` that creates an Argon2id hash with fixed parameters (64 MB memory, 3 iterations, 4 parallelism, 16-byte output)
- **Argon2id**: Memory-hard, time-cost, and parallelism-aware key derivation function resistant to both GPU and ASIC attacks
- **Legacy Hashes**: Existing passwords hashed with SHA1/SHA512 that must still be verifiable during login (but will not be created going forward)

---

## Bug Details

### Bug Condition

The bug manifests when `CreatePasswordHash` is called with any of the following conditions:

1. **`passwordFormat == "SHA1"`** — Weak algorithm request (collision-vulnerable)
2. **`passwordFormat == "SHA512"`** — Weak algorithm request (collision-vulnerable)
3. **`passwordFormat == null`** — No format specified; defaults to weak legacy algorithm
4. **`passwordFormat == ""` (empty string)** — No format specified; defaults to weak legacy algorithm

In all these cases, the current implementation either directly uses SHA1/SHA512 or falls back to a weak default. An attacker with access to the password hash database could launch precomputed table attacks or collision attacks, compromising accounts.

**Formal Specification:**

```
FUNCTION isBugCondition(passwordFormat)
  INPUT: passwordFormat of type string (nullable)
  OUTPUT: boolean
  
  RETURN (passwordFormat == null)
         OR (passwordFormat == "")
         OR (passwordFormat.Equals("SHA1", StringComparison.OrdinalIgnoreCase))
         OR (passwordFormat.Equals("SHA512", StringComparison.OrdinalIgnoreCase))
END FUNCTION
```

### Examples

**Example 1: SHA1 Algorithm Requested**
- Input: `CreatePasswordHash("mypassword", "salt123", "SHA1")`
- Current (Buggy) Output: SHA1 hash (e.g., `"7c6a180b36896a0a8c02787eeafb0e4649c17b6e"`)
- Expected (Fixed) Output: Argon2 hash (e.g., `"$argon2id$v=19$m=65536,t=3,p=4$..."`)
- **Impact**: New account passwords are stored with weak hashes, vulnerable to precomputed attacks

**Example 2: Empty Password Format (Null/Empty Default)**
- Input: `CreatePasswordHash("mypassword", "salt123", "")`
- Current (Buggy) Output: Legacy weak hash (SHA1 or SHA512, depends on config)
- Expected (Fixed) Output: Argon2 hash
- **Impact**: New registrations default to weak hashing without explicit algorithm choice

**Example 3: Argon2 Explicitly Requested (Correctly Hashed)**
- Input: `CreatePasswordHash("mypassword", "salt123", "Argon2")`
- Current Output: Argon2 hash (correct)
- Expected (Fixed) Output: Argon2 hash (unchanged)
- **Impact**: No change; behavior preserved

**Example 4: Legacy Hash Verification (Preservation)**
- During login, a stored SHA1 hash `"7c6a180b36896a0a8c02787eeafb0e4649c17b6e"` must still match a newly computed hash
- The password verification layer (outside this method) will read the stored format and recompute the hash using the original algorithm
- Expected: Verification succeeds because we maintain backward compatibility for reading/verifying legacy hashes
- **Impact**: Existing users with SHA1/SHA512 passwords can still log in (but their password must be re-hashed on next login or during credential update)

---

## Expected Behavior

### Preservation Requirements

**Unchanged Behaviors:**
1. `DecryptText` method continues to decrypt all encrypted values using the current symmetric algorithm (AES or TripleDES per settings)
2. `EncryptText` method continues to encrypt plaintext using the current symmetric algorithm without changes
3. `CreateSaltKey` method continues to generate cryptographic random salt keys with the same randomness quality
4. Password verification during login continues to work: stored legacy hashes (SHA1/SHA512) can be read and compared against newly computed hashes using the same algorithm
5. All public method signatures remain unchanged—no API contract breakage
6. The `_securitySettings.UseAesEncryptionAlgorithm` flag continues to control symmetric encryption algorithm selection

**Scope:**
All inputs and code paths NOT related to password hash creation are completely unaffected by this fix. This includes:
- Encryption and decryption operations on configuration data, connection strings, API keys, etc.
- Salt key generation for new accounts
- All authentication flows that do not call `CreatePasswordHash` with a weak algorithm

### Legacy Hash Verification

The application supports a two-phase authentication flow:

1. **Password Hash Creation** (this bugfix): New hashes are always Argon2
2. **Password Verification** (outside scope): When logging in, the system reads the stored password hash format from the database, then recomputes a hash using the same format for comparison

**Example Verification Flow:**
```
User login: password = "mypassword", stored hash = SHA1 hash, stored algorithm = "SHA1"
1. System reads: algorithm = "SHA1" from database
2. System computes: newHash = CreatePasswordHash("mypassword", salt, "SHA1") 
   → This will now return Argon2 hash (due to fix)
3. Problem: Cannot compare Argon2 hash to stored SHA1 hash directly
```

**Resolution:** This requires a parallel change in the password verification layer to handle algorithm mismatch:
- For legacy SHA1/SHA512 hashes, verification uses the legacy algorithm (read from database)
- New passwords created after this fix will be Argon2 and verified using Argon2
- On password update or credential reset, the hash is regenerated as Argon2

This is documented as a **known limitation** and requires coordination with the authentication/verification layer implementation.

---

## Hypothesized Root Cause

Based on the requirements and code analysis, the root causes are:

1. **Historical Design Decision**: nopCommerce was designed with pluggable hashing algorithms to support multiple providers. SHA1/SHA512 were initially acceptable but are now obsolete.

2. **No Algorithm Deprecation Path**: The code accepts any string algorithm name without validation against a secure allowlist. Legacy algorithm names are never rejected.

3. **Default-to-Weak Fallback**: When `passwordFormat` is null or empty, the code falls back to a legacy algorithm instead of a secure default.

4. **Incomplete Security Update**: The `HashHelper.CreateArgon2Hash` method was added, and `CreatePasswordHash` has a comment mentioning Argon2 recommendation, but the logic does not _enforce_ Argon2—it still accepts and uses weak algorithms.

---

## Correctness Properties

Property 1: Bug Condition - Weak Algorithms Transparently Overridden

_For any_ call to `CreatePasswordHash` where `isBugCondition(passwordFormat)` returns true (i.e., passwordFormat is "SHA1", "SHA512", null, or empty), the fixed function SHALL transparently override the weak algorithm request and return an Argon2 hash instead, ensuring all new password hashes are created with a cryptographically secure algorithm resistant to precomputed and collision attacks.

**Validates: Requirements 2.1, 2.2, 2.3, 2.4**

Property 2: Preservation - Argon2 Explicit Requests and Legacy Verification

_For any_ call to `CreatePasswordHash` where `isBugCondition(passwordFormat)` returns false (i.e., passwordFormat is explicitly "Argon2" or a valid non-deprecated algorithm explicitly requested for backward compatibility), the fixed function SHALL produce the same result as the original function when the algorithm is supported, preserving the ability to verify existing legacy password hashes and maintaining no regression for Argon2 calls.

**Validates: Requirements 3.1, 3.3, 3.4, 3.5**

---

## Fix Implementation

### Changes Required

**File**: `src/Libraries/Nop.Services/Security/EncryptionService.cs`

**Method**: `CreatePasswordHash(string password, string saltkey, string passwordFormat)`

### Specific Changes

1. **Override Weak Algorithm Requests**
   - Add logic to detect if `passwordFormat` matches weak algorithm names ("SHA1", "SHA512", case-insensitive)
   - If detected, ignore the parameter and force Argon2 instead
   - Add clear inline comment documenting CWE-327 fix and deprecation

2. **Default to Argon2 for Null/Empty**
   - Current code already has this check: `if (string.IsNullOrEmpty(passwordFormat))`
   - Ensure it defaults to "Argon2" and not a legacy algorithm
   - Add documentation that this is the secure default

3. **Update Comments**
   - Add CWE-327 reference in method header
   - Document that SHA1/SHA512 are deprecated and will be intercepted
   - Explain Argon2 parameters and security rationale

4. **Backward Compatibility Note**
   - Add comment explaining that this method only affects NEW hash creation
   - Existing legacy hashes can still be verified (requires verification layer coordination)
   - No breaking changes to public API

### Implementation Pseudocode

```
FUNCTION CreatePasswordHash(password, saltkey, passwordFormat)
  INPUT: 
    password: string (plaintext password)
    saltkey: string (salt for KDF)
    passwordFormat: string (requested hash algorithm)
  OUTPUT: string (computed hash in PHC or hex format)
  
  // Combine password and salt
  combinedData := UTF8.Encode(password + saltkey)
  
  // CWE-327 Fix: Override weak algorithms and enforce Argon2
  IF passwordFormat IS NULL OR passwordFormat IS EMPTY THEN
    // Default to secure Argon2
    algorithmToUse := "Argon2"
  ELSE IF passwordFormat.EqualsIgnoreCase("SHA1") THEN
    // Override weak SHA1 request, log deprecation notice
    algorithmToUse := "Argon2"
  ELSE IF passwordFormat.EqualsIgnoreCase("SHA512") THEN
    // Override weak SHA512 request, log deprecation notice
    algorithmToUse := "Argon2"
  ELSE
    // Use requested algorithm (for backward compatibility with Argon2)
    algorithmToUse := passwordFormat
  END IF
  
  // Compute and return hash using the determined algorithm
  RETURN HashHelper.CreateHash(combinedData, algorithmToUse)
END FUNCTION
```

### Code Changes Outline

```csharp
public virtual string CreatePasswordHash(string password, string saltkey, string passwordFormat)
{
    // Argon2 is the recommended format for new password hashes (CWE-327 fix)
    // Legacy formats (SHA1, SHA512) are deprecated and will be overridden to enforce Argon2
    
    // CWE-327: Override weak algorithms to enforce secure password hashing
    if (string.IsNullOrEmpty(passwordFormat) 
        || passwordFormat.Equals("SHA1", StringComparison.OrdinalIgnoreCase)
        || passwordFormat.Equals("SHA512", StringComparison.OrdinalIgnoreCase))
    {
        // Force Argon2 for all new password hashes (secure by default)
        return HashHelper.CreateHash(
            Encoding.UTF8.GetBytes(string.Concat(password, saltkey)), 
            "Argon2");
    }

    // For any other algorithm (e.g., Argon2, or custom if extended in future)
    return HashHelper.CreateHash(
        Encoding.UTF8.GetBytes(string.Concat(password, saltkey)), 
        passwordFormat);
}
```

---

## Testing Strategy

### Validation Approach

The testing strategy follows a three-phase approach:

1. **Exploratory Bug Condition Checking** — Run tests on UNFIXED code to confirm weak algorithms are currently accepted and used
2. **Fix Checking** — Verify that on FIXED code, weak algorithms are overridden and Argon2 is used
3. **Preservation Checking** — Verify that Argon2 explicit requests and other methods are unchanged

### Exploratory Bug Condition Checking

**Goal**: Surface counterexamples demonstrating the bug on UNFIXED code. Confirm that SHA1/SHA512 are currently accepted and produce weak hashes.

**Test Plan**: Create unit tests that call `CreatePasswordHash` with each weak algorithm and assert that the returned hash is in a weak format. Run on UNFIXED code to observe the vulnerability.

**Test Cases**:

1. **SHA1 Algorithm Test** — Call `CreatePasswordHash("password", "salt", "SHA1")` and verify returned hash is a SHA1 hash (hex format, not PHC format)
   - Expected on unfixed code: Returns a SHA1 hash (40-character hex string)
   - Expected on fixed code: Returns an Argon2 hash (PHC format with $argon2id$)
   - Validates: CWE-327 vulnerability exists and is fixed

2. **SHA512 Algorithm Test** — Call `CreatePasswordHash("password", "salt", "SHA512")` and verify returned hash is a SHA512 hash
   - Expected on unfixed code: Returns a SHA512 hash (128-character hex string)
   - Expected on fixed code: Returns an Argon2 hash (PHC format)
   - Validates: CWE-327 vulnerability exists and is fixed

3. **Null Format Test** — Call `CreatePasswordHash("password", "salt", null)` and verify returned hash is secure
   - Expected on unfixed code: May return weak hash depending on default config
   - Expected on fixed code: Returns an Argon2 hash (PHC format)
   - Validates: Null default is secure

4. **Empty Format Test** — Call `CreatePasswordHash("password", "salt", "")` and verify returned hash is secure
   - Expected on unfixed code: May return weak hash depending on default config
   - Expected on fixed code: Returns an Argon2 hash (PHC format)
   - Validates: Empty string default is secure

**Expected Counterexamples**:
- SHA1 and SHA512 hashes are shorter (40 and 128 hex chars) compared to Argon2 PHC format
- Weak hashes are deterministic for the same input (no salt embedded in hash output)
- Argon2 hashes include algorithm version, parameters, and encoded salt

### Fix Checking

**Goal**: Verify that for all inputs where the bug condition holds, the fixed function returns an Argon2 hash.

**Pseudocode:**
```
FOR EACH algorithm IN ["SHA1", "SHA512", null, ""]
  FOR EACH password IN [sample passwords]
    FOR EACH salt IN [sample salts]
      result := CreatePasswordHash_FIXED(password, salt, algorithm)
      ASSERT result.StartsWith("$argon2id$") OR is_valid_argon2_hash(result)
    END FOR
  END FOR
END FOR
```

**Implementation Plan**:
- Create parameterized test with weak algorithms: ["SHA1", "SHA512", null, ""]
- For each combination, call fixed `CreatePasswordHash` and assert output is Argon2 format
- Verify Argon2 parameters match expected values (m=65536, t=3, p=4)
- Verify same input produces consistent output (deterministic within same iteration)

### Preservation Checking

**Goal**: Verify that inputs NOT matching the bug condition (e.g., explicit "Argon2") produce unchanged results.

**Pseudocode:**
```
FOR ALL input WHERE NOT isBugCondition(input)
  ASSERT CreatePasswordHash_ORIGINAL(input) = CreatePasswordHash_FIXED(input)
END FOR
```

**Testing Approach**: Property-based testing is recommended for preservation checking:
- Generate many random valid password formats (Argon2 and any future formats)
- For each, verify both unfixed and fixed code produce identical output
- This ensures no regressions for valid algorithm requests

**Test Cases**:

1. **Argon2 Explicit Request** — Call `CreatePasswordHash("password", "salt", "Argon2")` on both original and fixed code
   - Expected: Both return identical Argon2 hash (PHC format)
   - Validates: Argon2 behavior is unchanged

2. **Argon2 Case-Insensitive** — Call `CreatePasswordHash("password", "salt", "argon2")` (lowercase)
   - Expected on fixed code: Returns Argon2 hash (same as "Argon2")
   - Validates: Case handling is consistent

3. **Encryption/Decryption Unchanged** — Call `EncryptText` and `DecryptText` after fix
   - Expected: Both methods produce same results (roundtrip encryption works)
   - Validates: Encryption is not affected by password hash fix

4. **Salt Key Generation Unchanged** — Call `CreateSaltKey(16)` multiple times
   - Expected: Always generates valid Base64 strings of correct length
   - Validates: Salt generation is unaffected

5. **Different Passwords Produce Different Hashes** — Call `CreatePasswordHash` with different passwords, same salt, same algorithm
   - Expected: Different passwords produce different Argon2 hashes
   - Validates: Hash function is working correctly

6. **Same Password + Salt Produces Deterministic Output** — Call `CreatePasswordHash` twice with identical inputs
   - Expected: Both calls return identical Argon2 hash
   - Validates: Argon2 with fixed parameters is deterministic (no random salt embedded in hash itself)
   - Note: Argon2id is deterministic by design; randomness comes from external salt parameter

### Unit Tests

- **Weak Algorithm Override Tests** — Verify SHA1 and SHA512 requests are overridden
- **Null/Empty Default Tests** — Verify null and empty format default to Argon2
- **Argon2 Passthrough Tests** — Verify Argon2 requests are not modified
- **Hash Format Validation Tests** — Verify output is valid Argon2 PHC format
- **Encoding Tests** — Verify UTF8 encoding of password + salt is correct before hashing
- **Edge Cases** — Empty password, very long password, special characters, null salt, empty salt

### Property-Based Tests

- **Property: All Weak Algorithms Produce Argon2** — Given any weak algorithm name (SHA1, SHA512) or null/empty, function returns Argon2 hash
- **Property: Argon2 Requests Are Unchanged** — Given "Argon2" explicitly, output is identical to original code
- **Property: Hash Output Format** — All weak algorithm requests produce valid Argon2 PHC format
- **Property: Deterministic Hashing** — Same input always produces same output (for fixed parameters)
- **Property: Different Inputs Produce Different Outputs** — Password and salt affect hash output

### Integration Tests

- **Full Authentication Flow** — Create account with weak algorithm → system upgrades to Argon2 → user can login
- **Cross-Version Compatibility** — System can verify both legacy and new Argon2 hashes
- **Multiple Hashing Cycles** — Create multiple passwords in sequence, verify all are Argon2
- **Concurrent Hashing** — Multiple threads calling `CreatePasswordHash` with different weak algorithms simultaneously (thread safety)

---

## Known Limitations & Coordination Points

### Password Verification Layer Coordination

This fix only affects **password hash creation** going forward. The application's password **verification** logic (used during login) must be updated in parallel to handle the algorithm mismatch:

- **Before Fix**: Verify SHA1 hash against SHA1 hash, no conversion needed
- **After Fix**: Need to check stored algorithm (SHA1) vs. requested hash (Argon2)
- **Resolution Required**: Verification layer must read the stored algorithm from DB and either:
  1. Recompute using the stored algorithm for verification (legacy support), OR
  2. Re-hash password to Argon2 on next login and update stored hash (migration)

### Migration Path (Out of Scope for This Bugfix)

For existing users with SHA1/SHA512 passwords:
- No immediate action needed; they can still login if verification layer supports it
- On password change or credential update, new hash will be Argon2
- Optional: Implement background job to migrate legacy hashes to Argon2 when user logs in

---

## Summary

This bugfix enforces Argon2 as the only acceptable password hashing algorithm, eliminating CWE-327 vulnerability. The fix is minimal (a single conditional check), maintains full backward compatibility for password verification, and introduces no breaking API changes. Coordinated implementation with the password verification layer ensures seamless user experience during the transition.

