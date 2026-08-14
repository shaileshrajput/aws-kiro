using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace Nop.Core;

/// <summary>
/// Hash helper class
/// </summary>
public partial class HashHelper
{
    /// <summary>
    /// Create a data hash
    /// </summary>
    /// <param name="data">The data for calculating the hash</param>
    /// <param name="hashAlgorithm">Hash algorithm</param>
    /// <param name="trimByteCount">The number of bytes, which will be used in the hash algorithm; leave 0 to use all array</param>
    /// <returns>Data hash</returns>
    public static string CreateHash(byte[] data, string hashAlgorithm, int trimByteCount = 0)
    {
        ArgumentException.ThrowIfNullOrEmpty(hashAlgorithm);

        // Handle Argon2 separately as it's not a standard CryptoConfig algorithm
        if (hashAlgorithm.Equals("Argon2", StringComparison.OrdinalIgnoreCase))
        {
            return CreateArgon2Hash(data);
        }

        var algorithm = (HashAlgorithm)CryptoConfig.CreateFromName(hashAlgorithm) ?? throw new ArgumentException("Unrecognized hash name");

        if (trimByteCount > 0 && data.Length > trimByteCount)
        {
            var newData = new byte[trimByteCount];
            Array.Copy(data, newData, trimByteCount);

            return BitConverter.ToString(algorithm.ComputeHash(newData)).Replace("-", string.Empty);
        }

        return BitConverter.ToString(algorithm.ComputeHash(data)).Replace("-", string.Empty);
    }

    /// <summary>
    /// Create an Argon2 password hash
    /// </summary>
    /// <param name="data">The password data to hash</param>
    /// <returns>Argon2 hash (PHC format)</returns>
    private static string CreateArgon2Hash(byte[] data)
    {
        var argon2id = new Argon2id(data)
        {
            DegreeOfParallelism = 4,
            Iterations = 3,
            MemorySize = 65536 // 64 MB
        };

        var hash = argon2id.GetBytes(16);
        
        // Return in PHC format for better portability
        return $"$argon2id$v=19$m=65536,t=3,p=4${Convert.ToBase64String(hash).TrimEnd('=')}";
    }
}