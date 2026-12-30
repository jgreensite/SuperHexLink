// Credit: https://scottlilly.com/create-better-random-numbers-in-c/
using System;
using System.Security.Cryptography;

namespace FDL.Library.Numeric
{
    /// <summary>
    /// A value-type, reproducible random stream for game simulations. SplitMix64
    /// fixes the sequence independently of the runtime's System.Random implementation.
    /// </summary>
    internal struct SeededRandom
    {
        private ulong _state;

        public SeededRandom(int seed)
        {
            _state = unchecked((uint)seed);
        }

        public int Next(int minimumInclusive, int maximumExclusive)
        {
            if (minimumInclusive >= maximumExclusive)
                throw new ArgumentOutOfRangeException(nameof(maximumExclusive));

            ulong range = (ulong)((long)maximumExclusive - minimumInclusive);
            // Reject values below the modulo threshold to avoid bias.
            ulong threshold = unchecked(0UL - range) % range;
            ulong value;
            do
            {
                value = NextUInt64();
            } while (value < threshold);

            return (int)(minimumInclusive + (long)(value % range));
        }

        private ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong value = _state;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }

    /// <summary>
    /// Cryptographically-strong random number helper.
    /// Uses <see cref="RandomNumberGenerator"/> (the modern, non-deprecated API).
    /// </summary>
    public static class RandomNumber
    {
        /// <summary>
        /// Returns a cryptographically-random integer in the inclusive range
        /// [<paramref name="minimumValue"/>, <paramref name="maximumValue"/>].
        /// </summary>
        public static int Between(int minimumValue, int maximumValue)
        {
            if (minimumValue > maximumValue)
                throw new ArgumentOutOfRangeException(nameof(minimumValue),
                    "minimumValue must be <= maximumValue");

            if (minimumValue == maximumValue)
                return minimumValue;

            byte[] randomNumber = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(randomNumber);
            }

            // Convert to a positive 31-bit value and map into the desired range.
            int value = BitConverter.ToInt32(randomNumber, 0) & int.MaxValue;
            int range = maximumValue - minimumValue + 1;
            return minimumValue + (value % range);
        }
    }
}