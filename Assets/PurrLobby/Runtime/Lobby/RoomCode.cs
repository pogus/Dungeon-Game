using System;

namespace PurrLobby
{
    public static class RoomCode
    {
        public const string Rules = "A-Z and 0-9, 4-12 characters. Case-insensitive.";
        public const string EditKey = "RoomCode";
        public const string RunKey = "RunCode";
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static bool TryNormalize(string input, out string code)
        {
            code = null;
            if (input == null) return false;
            var trimmed = input.Trim();
            if (trimmed.Length < 4 || trimmed.Length > 12) return false;
            foreach (char c in trimmed)
            {
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9'))
                    return false;
            }

            code = trimmed.ToUpperInvariant();
            return true;
        }

        public static string RandomCode()
        {
            var chars = new char[6];
            var bytes = new byte[chars.Length];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            for (int i = 0; i < chars.Length; i++)
                chars[i] = Alphabet[bytes[i] % Alphabet.Length];
            return new string(chars);
        }

        public static int RunSeed(string input)
        {
            string code;
            if (!TryNormalize(input, out code))
                throw new ArgumentException("Invalid room code.", nameof(input));

            uint hash = 2166136261u;
            foreach (char c in code)
                hash = unchecked((hash ^ c) * 16777619u);
            return Positive(hash);
        }

        public static int FloorSeed(int runSeed, int levelIndex)
        {
            unchecked
            {
                uint hash = (uint)runSeed + 0x9E3779B9u * ((uint)levelIndex + 1u);
                hash = (hash ^ (hash >> 16)) * 0x85EBCA6Bu;
                hash = (hash ^ (hash >> 13)) * 0xC2B2AE35u;
                return Positive(hash ^ (hash >> 16));
            }
        }

        private static int Positive(uint value) { return Math.Max(1, (int)(value & 0x7FFFFFFFu)); }
    }
}
