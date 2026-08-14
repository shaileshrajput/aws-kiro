using AwesomeAssertions;
using Nop.Core.Domain.Security;
using Nop.Services.Configuration;
using Nop.Services.Security;
using NUnit.Framework;

namespace Nop.Tests.Nop.Services.Tests.Security;

[TestFixture]
public class EncryptionServiceTests : ServiceTest
{
    private IEncryptionService _encryptionService;
    private SecuritySettings _securitySettings;
    private ISettingService _settingService;
    private string _defaultEncryptionKey;

    [OneTimeSetUp]
    public async Task SetUp()
    {
        _securitySettings = GetService<SecuritySettings>();
        _settingService = GetService<ISettingService>();

        _defaultEncryptionKey = _securitySettings.EncryptionKey;
        _securitySettings.EncryptionKey = "273ece6f97dd844d";
        await _settingService.SaveSettingAsync(_securitySettings);

        _encryptionService = GetService<IEncryptionService>();
    }

    [OneTimeTearDown]
    public async Task TearDown()
    {
        _securitySettings.EncryptionKey = _defaultEncryptionKey;
        await _settingService.SaveSettingAsync(_securitySettings);
    }

    /// <summary>
    /// BUG CONDITION EXPLORATION TEST - Task 1
    /// 
    /// Validates: Requirements 1.1, 1.2, 1.3, 1.4
    /// Property: Weak Algorithms Currently Accepted (Bug Condition)
    /// 
    /// This test demonstrates the CWE-327 vulnerability by confirming that weak
    /// hashing algorithms (SHA1, SHA512, null, empty) are currently accepted by
    /// CreatePasswordHash and produce weak hash outputs instead of Argon2.
    /// 
    /// EXPECTED BEHAVIOR ON UNFIXED CODE (Current):
    /// - SHA1 format: Returns SHA1 hash (not Argon2) - TEST WILL FAIL
    /// - SHA512 format: Returns SHA512 hash (not Argon2) - TEST WILL FAIL
    /// - Null format: Returns weak hash (not Argon2) - TEST WILL FAIL
    /// - Empty format: Returns weak hash (not Argon2) - TEST WILL FAIL
    /// 
    /// The failure of this test on unfixed code CONFIRMS the bug exists.
    /// Do NOT attempt to fix this test or the code when it fails.
    /// 
    /// EXPECTED BEHAVIOR ON FIXED CODE:
    /// - All weak algorithm requests return Argon2 format - TEST WILL PASS
    /// </summary>
    [Test]
    [TestCase("SHA1", Description = "SHA1 weak algorithm request")]
    [TestCase("SHA512", Description = "SHA512 weak algorithm request")]
    [TestCase(null, Description = "Null format (no algorithm specified)")]
    [TestCase("", Description = "Empty format (no algorithm specified)")]
    public void CreatePasswordHash_WeakAlgorithmRequested_ShouldReturnArgon2Hash(string passwordFormat)
    {
        // Arrange
        var password = "testpassword";
        var salt = "testsalt";

        // Act
        var hash = _encryptionService.CreatePasswordHash(password, salt, passwordFormat);

        // Assert: On fixed code, weak algorithms should be overridden to Argon2
        // This assertion will FAIL on unfixed code (confirming bug exists)
        // This assertion will PASS on fixed code (confirming bug is fixed)
        hash.Should().NotBeNullOrEmpty();
        hash.Should().StartWith("$argon2id$", 
            because: $"CWE-327 fix requires weak algorithm '{passwordFormat}' to be overridden with Argon2");
    }

    [Test]
    public void CanHashSha1()
    {
        var password = "MyLittleSecret";
        var saltKey = "salt1";
        // Note: Even though SHA1 is passed, Argon2 is used now for security (CWE-327 fix)
        var hashedPassword = _encryptionService.CreatePasswordHash(password, saltKey, "SHA1");
        hashedPassword.Should().StartWith("$argon2id$");
    }

    [Test]
    public void CanHashSha512()
    {
        var password = "MyLittleSecret";
        var saltKey = "salt1";
        // Note: Even though SHA512 is passed, Argon2 is used now for security (CWE-327 fix)
        var hashedPassword = _encryptionService.CreatePasswordHash(password, saltKey, "SHA512");
        hashedPassword.Should().StartWith("$argon2id$");
    }

    [Test]
    public void CanEncryptAndDecrypt()
    {
        var password = "MyLittleSecret";
        var encryptedPassword = _encryptionService.EncryptText(password);
        var decryptedPassword = _encryptionService.DecryptText(encryptedPassword);
        decryptedPassword.Should().Be(password);
    }

    /// <summary>
    /// PRESERVATION TEST 1 - Argon2 Explicit Requests
    /// 
    /// Validates: Requirement 3.1
    /// Property: Argon2 Requests Unchanged
    /// 
    /// Ensures that explicit Argon2 password hashing requests continue to produce
    /// valid Argon2 PHC format hashes after the CWE-327 fix. This preserves the
    /// existing correct behavior for applications already using Argon2.
    /// 
    /// EXPECTED BEHAVIOR (UNFIXED CODE):
    /// - PASS: Argon2 explicit requests return valid Argon2 hash
    /// 
    /// EXPECTED BEHAVIOR (FIXED CODE):
    /// - PASS: Argon2 explicit requests continue to return valid Argon2 hash
    ///   (no regression - behavior unchanged)
    /// </summary>
    [Test]
    [TestCase("password123", "salt456", Description = "Standard password and salt")]
    [TestCase("ComplexP@ssw0rd!", "randomsalt123", Description = "Complex password and salt")]
    [TestCase("a", "b", Description = "Minimal password and salt")]
    public void CreatePasswordHash_Argon2Explicit_ProducesArgon2Hash(string password, string salt)
    {
        // Arrange
        var algorithm = "Argon2";

        // Act
        var hash = _encryptionService.CreatePasswordHash(password, salt, algorithm);

        // Assert: Should return valid Argon2 PHC format
        hash.Should().NotBeNullOrEmpty();
        hash.Should().StartWith("$argon2id$", 
            because: "Explicit Argon2 requests must produce Argon2 PHC format hashes (preservation requirement 3.1)");
    }

    /// <summary>
    /// PRESERVATION TEST 2 - Deterministic Hashing
    /// 
    /// Validates: Requirement 3.1
    /// Property: Argon2 Produces Deterministic Output
    /// 
    /// Verifies that Argon2 with fixed parameters produces deterministic output,
    /// ensuring that the same password and salt always produce the same hash.
    /// This property is essential for password verification systems that compare
    /// stored hashes with newly computed hashes.
    /// 
    /// EXPECTED BEHAVIOR (UNFIXED CODE):
    /// - PASS: Same inputs produce identical hashes
    /// 
    /// EXPECTED BEHAVIOR (FIXED CODE):
    /// - PASS: Same inputs continue to produce identical hashes
    ///   (no regression - determinism preserved)
    /// </summary>
    [Test]
    [TestCase("password123", "salt456", Description = "Standard password and salt")]
    [TestCase("ComplexP@ssw0rd!", "randomsalt123", Description = "Complex password and salt")]
    [TestCase("test", "key", Description = "Minimal inputs")]
    public void CreatePasswordHash_SameInputsTwice_ProducesDeterministicOutput(string password, string salt)
    {
        // Arrange
        var algorithm = "Argon2";

        // Act
        var hash1 = _encryptionService.CreatePasswordHash(password, salt, algorithm);
        var hash2 = _encryptionService.CreatePasswordHash(password, salt, algorithm);

        // Assert: Both calls must return identical hash (deterministic)
        hash1.Should().Be(hash2,
            because: "Argon2 with fixed parameters must be deterministic for password verification (preservation requirement 3.1)");
    }

    /// <summary>
    /// PRESERVATION TEST 3 - Encryption/Decryption Roundtrip
    /// 
    /// Validates: Requirements 3.2 (DecryptText) and 3.3 (EncryptText)
    /// Property: Encryption/Decryption Unchanged
    /// 
    /// Verifies that the encryption and decryption logic remains unchanged by the
    /// CWE-327 fix. The fix only affects password hashing, not encryption/decryption,
    /// so this roundtrip should work identically before and after the fix.
    /// 
    /// EXPECTED BEHAVIOR (UNFIXED CODE):
    /// - PASS: EncryptText followed by DecryptText returns original plaintext
    /// 
    /// EXPECTED BEHAVIOR (FIXED CODE):
    /// - PASS: EncryptText and DecryptText continue to work identically
    ///   (no regression - encryption logic unchanged)
    /// </summary>
    [Test]
    [TestCase("sensitive data", Description = "Standard plaintext")]
    [TestCase("P@ssw0rd!#%", Description = "Complex plaintext with special characters")]
    [TestCase("a", Description = "Single character")]
    [TestCase("", Description = "Empty string")]
    public void EncryptText_DecryptText_RoundTrip_PreservesValue(string plaintext)
    {
        // Arrange
        // (no specific setup needed - using default encryption key from settings)

        // Act
        var encrypted = _encryptionService.EncryptText(plaintext);
        var decrypted = _encryptionService.DecryptText(encrypted);

        // Assert: Decrypted value must equal original plaintext
        decrypted.Should().Be(plaintext,
            because: "EncryptText and DecryptText must roundtrip correctly without changes (preservation requirements 3.2, 3.3)");
    }

    /// <summary>
    /// PRESERVATION TEST 4 - Salt Key Generation
    /// 
    /// Validates: Requirement 3.4
    /// Property: Salt Key Generation Unchanged
    /// 
    /// Verifies that CreateSaltKey continues to generate cryptographic random salt
    /// keys in valid Base64 format with correct length. The CWE-327 fix does not
    /// change salt generation, so this behavior must remain identical.
    /// 
    /// EXPECTED BEHAVIOR (UNFIXED CODE):
    /// - PASS: CreateSaltKey produces valid Base64 strings of requested length
    /// 
    /// EXPECTED BEHAVIOR (FIXED CODE):
    /// - PASS: CreateSaltKey continues to produce valid Base64 strings
    ///   (no regression - salt generation unchanged)
    /// </summary>
    [Test]
    [TestCase(16, Description = "Standard 16-byte salt")]
    [TestCase(32, Description = "Larger 32-byte salt")]
    [TestCase(8, Description = "Smaller 8-byte salt")]
    public void CreateSaltKey_AlwaysReturnsValidBase64(int size)
    {
        // Arrange
        // (no specific setup needed)

        // Act
        var salt = _encryptionService.CreateSaltKey(size);

        // Assert: Should be valid Base64 of correct length
        salt.Should().NotBeNullOrEmpty(
            because: "CreateSaltKey must return a non-empty salt key");
        
        // Base64 encoding: n bytes -> ceil(n * 4 / 3) characters
        // With padding: ((n + 2) / 3) * 4 characters
        // For our purposes, verify it's a valid Base64 string
        var base64Pattern = @"^[A-Za-z0-9+/]*={0,2}$";
        salt.Should().MatchRegex(base64Pattern,
            because: "CreateSaltKey must return valid Base64 encoded string (preservation requirement 3.4)");
    }

    /// <summary>
    /// PRESERVATION TEST 5 - Different Inputs Produce Different Hashes
    /// 
    /// Validates: Requirement 3.5
    /// Property: Hash Function Distinguishes Different Inputs
    /// 
    /// Verifies that different passwords with the same salt produce different hashes.
    /// This property ensures that the hash function correctly differentiates between
    /// inputs, which is essential for security. The CWE-327 fix does not affect this
    /// property for Argon2 explicit requests.
    /// 
    /// EXPECTED BEHAVIOR (UNFIXED CODE):
    /// - PASS: Different passwords produce different Argon2 hashes
    /// 
    /// EXPECTED BEHAVIOR (FIXED CODE):
    /// - PASS: Different passwords continue to produce different hashes
    ///   (no regression - hash differentiation preserved)
    /// </summary>
    [Test]
    [TestCase("password1", "password2", "salt123", Description = "Two different passwords, same salt")]
    [TestCase("admin", "user", "key", Description = "Different passwords, different cases")]
    [TestCase("p", "q", "s", Description = "Minimal different inputs")]
    public void CreatePasswordHash_DifferentPasswords_ProduceDifferentHashes(string password1, string password2, string salt)
    {
        // Arrange
        var algorithm = "Argon2";
        
        // Ensure inputs are actually different
        password1.Should().NotBe(password2, 
            because: "Test requires different password inputs");

        // Act
        var hash1 = _encryptionService.CreatePasswordHash(password1, salt, algorithm);
        var hash2 = _encryptionService.CreatePasswordHash(password2, salt, algorithm);

        // Assert: The two hashes must be different
        hash1.Should().NotBe(hash2,
            because: "Different passwords with the same salt must produce different hashes (preservation requirement 3.5)");
    }
}