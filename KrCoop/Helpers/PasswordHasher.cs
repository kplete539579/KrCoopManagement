using System;
using System.Security.Cryptography;

namespace KrCoop.Helpers
{
    /// <summary>
    /// Industry-standard PBKDF2 password hasher using built-in .NET cryptography.
    /// Compatible with seed data created in Phase 1.
    /// </summary>
    public static class PasswordHasher
    {
        private const int SaltSize = 16;        // 128-bit salt
        private const int KeySize = 32;         // 256-bit subkey
        private const int Iterations = 100000;  // 100,000 iterations for defense against brute force

        /// <summary>
        /// Generates a cryptographic salt and hashes the password.
        /// </summary>
        public static void HashPassword(string password, out string saltBase64, out string hashBase64)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                KeySize
            );

            saltBase64 = Convert.ToBase64String(salt);
            hashBase64 = Convert.ToBase64String(hash);
        }

        /// <summary>
        /// Verifies an entered plain-text password against stored salt and hash.
        /// </summary>
        public static bool VerifyPassword(string enteredPassword, string storedSaltBase64, string storedHashBase64)
        {
            if (string.IsNullOrWhiteSpace(enteredPassword) ||
                string.IsNullOrWhiteSpace(storedSaltBase64) ||
                string.IsNullOrWhiteSpace(storedHashBase64))
            {
                return false;
            }

            byte[] salt = Convert.FromBase64String(storedSaltBase64);
            byte[] expectedHash = Convert.FromBase64String(storedHashBase64);

            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                enteredPassword,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                KeySize
            );

            // Cryptographic constant-time comparison to prevent timing attacks
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
    }
}