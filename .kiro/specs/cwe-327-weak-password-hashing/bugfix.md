# Bugfix Requirements: CWE-327 Weak Password Hashing

## Introduction

The EncryptionService.CreatePasswordHash method currently supports cryptographically weak hashing algorithms (SHA1, SHA512) for password hashing. These algorithms are obsolete and vulnerable to collision attacks, violating CWE-327 security standards. This bugfix upgrades the default algorithm to Argon2 (a modern, secure key derivation function) while maintaining backward compatibility with existing passwords hashed using legacy algorithms.

## Bug Analysis

### Current Behavior (Defect)

1.1 WHEN CreatePasswordHash is called with passwordFormat "SHA1" THEN the system hashes the password using the weak SHA1 algorithm
1.2 WHEN CreatePasswordHash is called with passwordFormat "SHA512" THEN the system hashes the password using the weak SHA512 algorithm
1.3 WHEN CreatePasswordHash is called with an empty or null passwordFormat THEN the system defaults to a weak legacy hashing algorithm instead of Argon2
1.4 WHEN CreatePasswordHash is called with no explicit passwordFormat parameter THEN the system does not use a secure password derivation function by default

### Expected Behavior (Correct)

2.1 WHEN CreatePasswordHash is called with passwordFormat "SHA1" THEN the system SHALL use Argon2 for hashing (ignoring the deprecated SHA1 request) to prevent weak hashing
2.2 WHEN CreatePasswordHash is called with passwordFormat "SHA512" THEN the system SHALL use Argon2 for hashing (ignoring the deprecated SHA512 request) to prevent weak hashing
2.3 WHEN CreatePasswordHash is called with an empty or null passwordFormat THEN the system SHALL default to Argon2 as the secure hashing algorithm
2.4 WHEN CreatePasswordHash is called with no explicit passwordFormat parameter THEN the system SHALL use Argon2 as the default secure password derivation function

### Unchanged Behavior (Regression Prevention)

3.1 WHEN CreatePasswordHash is called with passwordFormat "Argon2" THEN the system SHALL CONTINUE TO hash the password using Argon2 with the same parameters
3.2 WHEN DecryptText is called with an encrypted value THEN the system SHALL CONTINUE TO decrypt correctly without any changes to the decryption logic
3.3 WHEN EncryptText is called with plaintext THEN the system SHALL CONTINUE TO encrypt using the current encryption algorithm without any changes
3.4 WHEN CreateSaltKey is called THEN the system SHALL CONTINUE TO generate cryptographic random salt keys using the same method
3.5 WHEN verifying an existing password hashed with legacy algorithms (SHA1, SHA512) THEN the system SHALL CONTINUE TO verify correctly by supporting hash algorithm flexibility in the verification layer (when reading back)
