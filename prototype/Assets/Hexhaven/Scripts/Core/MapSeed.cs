using System.Globalization;

namespace Hexhaven.Core
{
    /// <summary>Turns shared or typed text into an island seed. The same text gives the same island on every machine.</summary>
    public static class MapSeed
    {
        public const int MaxLength = 24;

        /// <summary>Whole numbers are used as they are; any other text is hashed. False if the text can't be a seed.</summary>
        public static bool TryParse(string text, out int seed)
        {
            seed = 0;
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.Length > MaxLength) return false;
            foreach (char c in text) if (char.IsControl(c)) return false;   // e.g. several copied lines
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out seed)) return true;

            // FNV-1a. string.GetHashCode is not guaranteed to match between machines or versions.
            uint hash = 2166136261;
            unchecked { foreach (char c in text) hash = (hash ^ c) * 16777619; }
            seed = (int)(hash % 1000000000);
            return true;
        }
    }
}
