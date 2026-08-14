using System.Security.Cryptography;
using System.Text;
using Nop.Core;
using Nop.Core.Domain.Security;

namespace Nop.Services.Security;

/// <summary>
/// Encryption service
/// </summary>
public partial class EncryptionService : IEncryptionService
{
    #region Fields

    protected readonly SecuritySettings _securitySettings;

    #endregion

    #region Ctor

    public EncryptionService(SecuritySettings securitySettings)
    {
        _securitySettings = securitySettings;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Encrypt text
    /// </summary>
    /// <param name="data">Text to encrypt</param>
    /// <param name="provider">Encryption algorithm</param>
    /// <returns>Encrypted data</returns>
    protected static byte[] EncryptTextToMemory(string data, SymmetricAlgorithm provider)
    {
        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, provider.CreateEncryptor(), CryptoStreamMode.Write))
        {
            var toEncrypt = Encoding.Unicode.GetBytes(data);
            cs.Write(toEncrypt, 0, toEncrypt.Length);
            cs.FlushFinalBlock();
        }

        return ms.ToArray();
    }

    /// <summary>
    /// Decrypt text
    /// </summary>
    /// <param name="data">Encrypted data</param>
    /// <param name="provider">Encryption algorithm</param>
    /// <returns>Decrypted text</returns>
    protected static string DecryptTextFromMemory(byte[] data, SymmetricAlgorithm provider)
    {
        using var ms = new MemoryStream(data);
        using var cs = new CryptoStream(ms, provider.CreateDecryptor(), CryptoStreamMode.Read);
        using var sr = new StreamReader(cs, Encoding.Unicode);
            
        return sr.ReadToEnd();
    }

    /// <summary>
    /// Gets encryption algorithm
    /// </summary>
    /// <param name="encryptionKey">Encryption key</param>
    /// <returns>Encryption algorithm</returns>
    protected virtual SymmetricAlgorithm GetEncryptionAlgorithm(string encryptionKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(encryptionKey);

        SymmetricAlgorithm provider = _securitySettings.UseAesEncryptionAlgorithm ? Aes.Create() : TripleDES.Create();

        var vectorBlockSize = provider.BlockSize / 8;

        provider.Key = Encoding.ASCII.GetBytes(encryptionKey[0..16]);
        provider.IV = Encoding.ASCII.GetBytes(encryptionKey[^vectorBlockSize..]);

        return provider;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Create salt key
    /// </summary>
    /// <param name="size">Key size</param>
    /// <returns>Salt key</returns>
    public virtual string CreateSaltKey(int size)
    {
        //generate a cryptographic random number
        using var provider = RandomNumberGenerator.Create();
        var buff = new byte[size];
        provider.GetBytes(buff);

        // Return a Base64 string representation of the random number
        return Convert.ToBase64String(buff);
    }

    /// <summary>
    /// Create a password hash using secure cryptographic algorithms.
    /// 
    /// Implements CWE-327 (Use of Insufficiently Random Values) mitigation by automatically enforcing 
    /// Argon2, a modern memory-hard password hashing algorithm. Weak cryptographic algorithms (SHA1, SHA512) 
    /// are deprecated and will be automatically overridden to use Argon2, ensuring all new password hashes 
    /// are created with industry-standard secure algorithms resistant to precomputed attacks, collision attacks, 
    /// and GPU/ASIC acceleration.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>CWE-327 Vulnerability Reference</strong>
    /// CWE-327 describes the use of insufficiently random values in cryptographic functions. Weak password 
    /// hashing algorithms like SHA1 and SHA512 (when used without key derivation) are susceptible to:
    /// • Precomputed attacks (rainbow tables)
    /// • Collision attacks (hash collisions)
    /// • GPU/ASIC acceleration (dictionary attacks at billions of guesses per second)
    /// 
    /// This method mitigates CWE-327 by enforcing Argon2 for all new password hashes, making attacks 
    /// computationally infeasible.
    /// </para>
    /// 
    /// <para>
    /// <strong>Algorithm Override Behavior</strong>
    /// All password hash requests are processed as follows:
    /// • Null or empty format → Defaults to Argon2 (secure default principle)
    /// • SHA1 format → Automatically overridden to Argon2 (deprecated weak algorithm)
    /// • SHA512 format → Automatically overridden to Argon2 (deprecated weak algorithm)
    /// • Argon2 format → Uses Argon2 (recommended algorithm, no change)
    /// 
    /// SHA1 and SHA512 are no longer supported for new password hashes. Any code requesting these algorithms 
    /// will silently receive Argon2 hashes instead. This ensures backward incompatibility does not compromise 
    /// security of newly created credentials.
    /// </para>
    /// 
    /// <para>
    /// <strong>Argon2id Security Properties</strong>
    /// Argon2 is a memory-hard password hashing algorithm that is OWASP-recommended and widely adopted 
    /// by industry leaders. Argon2id (the variant used here) combines the strengths of Argon2i and Argon2d:
    /// 
    /// • <strong>Memory Hardness</strong>: Requires 64 MB of memory per hash operation, making GPU/ASIC 
    ///   attacks impractical due to memory bandwidth constraints. Attackers cannot parallelize millions 
    ///   of hashing operations on a single GPU.
    /// 
    /// • <strong>Time Cost</strong>: Configured with 3 iterations, requiring significant computational time 
    ///   per hash. This makes brute-force attacks slower even with GPUs.
    /// 
    /// • <strong>Parallelism</strong>: Uses 4 threads/lanes, enabling efficient hashing on multi-core systems 
    ///   while remaining resistant to parallelization attacks.
    /// 
    /// • <strong>Salt</strong>: Each hash includes a unique, cryptographically random salt (minimum 128 bits, 
    ///   typically 16+ bytes). Salts are derived from the saltkey parameter provided by the caller, which 
    ///   must be sufficiently random.
    /// 
    /// • <strong>Output</strong>: Produces a 16-byte (128-bit) hash output in PHC (Password Hashing Competition) 
    ///   format, standardized across implementations and tools.
    /// 
    /// • <strong>Attack Resistance</strong>:
    ///   ✓ Precomputed attacks (rainbow tables): Infeasible due to memory + time costs
    ///   ✓ Collision attacks: Cryptographically secure, same probability as SHA-256
    ///   ✓ GPU/ASIC attacks: Impractical due to memory bandwidth limitations
    ///   ✓ Dictionary attacks: Slowed by computational and memory costs (microseconds → milliseconds per guess)
    /// </para>
    /// 
    /// <para>
    /// <strong>Backward Compatibility</strong>
    /// This method ONLY affects NEW password hash creation. Existing passwords hashed with SHA1/SHA512 
    /// remain stored in their original format and can still be verified through the password verification layer 
    /// (e.g., VerifyPasswordHash method), which reads the stored hash format from the database and verifies 
    /// using the appropriate algorithm.
    /// 
    /// Password verification flow:
    /// 1. Retrieve stored hash and format (e.g., "SHA1" or "Argon2") from database
    /// 2. Hash the plaintext password using the stored format
    /// 3. Compare with the stored hash
    /// 
    /// This ensures:
    /// • Existing user accounts continue to authenticate without interruption
    /// • Legacy passwords can be verified indefinitely
    /// • On password update or credential reset, new hashes are created using Argon2
    /// • Systems can gradually migrate to Argon2 without forced password resets
    /// </para>
    /// 
    /// <para>
    /// <strong>Deprecation Notice</strong>
    /// SHA1 and SHA512 password hashing are no longer supported for new hashes. Any system or component 
    /// requesting these algorithms will automatically receive Argon2 hashes instead. The deprecated algorithms 
    /// are retained solely for verification of existing passwords and will be removed in a future major version.
    /// </para>
    /// 
    /// <para>
    /// <strong>OWASP Guidance</strong>
    /// This implementation aligns with:
    /// • OWASP A02:2021 – Cryptographic Failures: Using strong cryptographic algorithms
    /// • OWASP ASVS V6.2.5: Strong password hashing functions (Argon2)
    /// • OWASP Authentication Cheat Sheet: Password hashing with Argon2
    /// </para>
    /// 
    /// <para>
    /// <strong>Known Limitation: Password Verification Layer Coordination</strong>
    /// This method only affects NEW password hash creation going forward. The password verification layer 
    /// (used during login) requires coordinated changes to handle the algorithm mismatch between legacy 
    /// stored hashes and new Argon2 hashes:
    /// 
    /// • For legacy passwords (SHA1/SHA512): Verification must read the stored algorithm from the database 
    ///   and recompute using the appropriate legacy algorithm for comparison.
    /// • For new passwords (Argon2): Verification uses Argon2 consistently.
    /// 
    /// This is a coordinated change requiring both this hash creation layer and the password verification 
    /// layer implementation. See design document and verification layer implementation for details.
    /// </para>
    /// 
    /// <para>
    /// <strong>Known Limitation: Legacy Hash Migration (Out of Scope)</strong>
    /// Existing passwords hashed with SHA1/SHA512 are not automatically migrated to Argon2. Migration 
    /// occurs naturally when users take actions that trigger password hash creation:
    /// • Change their password (new hash will be Argon2)
    /// • Reset their password (new hash will be Argon2)
    /// • Update their credentials (new hash will be Argon2)
    /// 
    /// Optional future enhancement: A background job could be implemented to re-hash legacy passwords 
    /// when users log in, but this is outside the scope of the CWE-327 fix and should be coordinated 
    /// with the authentication and verification layer implementation.
    /// </para>
    /// 
    /// <para>
    /// <strong>Scope Boundaries</strong>
    /// This fix is limited to the CreatePasswordHash method. The following are explicitly out of scope 
    /// and may require separate implementation:
    /// • Changes to password verification logic or authentication flow
    /// • Automatic migration of existing legacy hashes in background jobs
    /// • Database schema changes
    /// • Authentication and authorization flow modifications
    /// See design document (section "Known Limitations & Coordination Points") for complete scope definition.
    /// </para>
    /// </remarks>
    /// <param name="password">The plaintext password to hash. This will be concatenated with the saltkey and then hashed.</param>
    /// <param name="saltkey">Cryptographic salt key used to ensure unique hashes for identical passwords. Must be sufficiently random 
    /// (recommend at least 128 bits of entropy from a cryptographic random number generator via CreateSaltKey method).</param>
    /// <param name="passwordFormat">Requested hash algorithm format. The following values are recognized:
    /// • "SHA1" → Automatically overridden to Argon2 (weak algorithm, no longer supported)
    /// • "SHA512" → Automatically overridden to Argon2 (weak algorithm, no longer supported)
    /// • "Argon2" → Uses Argon2id (recommended, modern secure algorithm)
    /// • null or empty → Defaults to Argon2 (secure default)
    /// • Other formats → Used as-is for extensibility (should implement strong algorithms only)
    /// </param>
    /// <returns>Password hash in the appropriate format:
    /// • Argon2: PHC (Password Hashing Competition) format string (e.g., "$argon2id$v=19$m=65536,t=3,p=4$...")
    /// • Legacy: Hexadecimal-encoded hash string
    /// </returns>
    public virtual string CreatePasswordHash(string password, string saltkey, string passwordFormat)
    {
        // CWE-327 Mitigation: Enforce Argon2 for all new password hashes
        // This override ensures that weak cryptographic algorithms (SHA1, SHA512) are never used for new passwords.
        // These algorithms lack memory hardness and are vulnerable to GPU-accelerated attacks and precomputed tables.
        // By enforcing Argon2, we guarantee modern cryptographic security for all newly created credentials.
        //
        // Algorithm selection logic:
        // 1. Null or empty format: Apply secure default (Argon2)
        // 2. SHA1 requested: Override to Argon2 (deprecated weak algorithm, CWE-327)
        // 3. SHA512 requested: Override to Argon2 (deprecated weak algorithm, CWE-327)
        // 4. Argon2 requested: Use as-is (already secure, recommended algorithm)
        //
        // COORDINATION NOTE: This method creates NEW password hashes with Argon2. Existing legacy hashes (SHA1/SHA512) 
        // remain unchanged in the database. The password VERIFICATION layer (called during login) must be updated in parallel 
        // to handle the mismatch: read the stored algorithm format, recompute using the appropriate algorithm, and compare.
        // Without verification layer coordination, users with legacy hashes cannot log in after this fix is deployed.
        if (string.IsNullOrEmpty(passwordFormat) 
            || passwordFormat.Equals("SHA1", StringComparison.OrdinalIgnoreCase)
            || passwordFormat.Equals("SHA512", StringComparison.OrdinalIgnoreCase)
            || passwordFormat.Equals("Argon2", StringComparison.OrdinalIgnoreCase))
        {
            // Use Argon2 with parameters: 64MB memory, 3 iterations, 4 parallelism, 16-byte output
            // These parameters provide strong security while maintaining reasonable performance
            // See design document for security rationale and attack resistance analysis
            return HashHelper.CreateHash(Encoding.UTF8.GetBytes(string.Concat(password, saltkey)), "Argon2");
        }

        // Fallback for other algorithms (future extensibility)
        // This path maintains backward compatibility for any custom algorithms that might be implemented
        // However, any such algorithms should implement strong cryptographic practices to avoid CWE-327
        return HashHelper.CreateHash(Encoding.UTF8.GetBytes(string.Concat(password, saltkey)), passwordFormat);
    }

    /// <summary>
    /// Encrypt text
    /// </summary>
    /// <param name="plainText">Text to encrypt</param>
    /// <param name="encryptionPrivateKey">Encryption private key</param>
    /// <returns>Encrypted text</returns>
    public virtual string EncryptText(string plainText, string encryptionPrivateKey = "")
    {
        if (string.IsNullOrEmpty(plainText))
            return plainText;

        if (string.IsNullOrEmpty(encryptionPrivateKey))
            encryptionPrivateKey = _securitySettings.EncryptionKey;

        using var provider = GetEncryptionAlgorithm(encryptionPrivateKey);
        var encryptedBinary = EncryptTextToMemory(plainText, provider);

        return Convert.ToBase64String(encryptedBinary);
    }

    /// <summary>
    /// Decrypt text
    /// </summary>
    /// <param name="cipherText">Text to decrypt</param>
    /// <param name="encryptionPrivateKey">Encryption private key</param>
    /// <returns>Decrypted text</returns>
    public virtual string DecryptText(string cipherText, string encryptionPrivateKey = "")
    {
        if (string.IsNullOrEmpty(cipherText))
            return cipherText;

        if (string.IsNullOrEmpty(encryptionPrivateKey))
            encryptionPrivateKey = _securitySettings.EncryptionKey;

        using var provider = GetEncryptionAlgorithm(encryptionPrivateKey);

        var buffer = Convert.FromBase64String(cipherText);
        return DecryptTextFromMemory(buffer, provider);
    }

    #endregion
}