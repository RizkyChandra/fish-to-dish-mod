using System;
using System.Linq;
using System.Numerics;
using System.Reflection;

namespace FishToDishMods.Core
{
    /// <summary>
    /// Money in this game is a BigInteger (idle-game huge numbers). This builds a value of
    /// whatever numeric type a target method/field actually expects: System.Numerics.BigInteger,
    /// the game's own BigInt struct, or a plain long/int.
    /// </summary>
    public static class BigIntHelper
    {
        /// <summary>Parse user input like "1000000", "1e9", "1.5b", "2.3m", "500k".</summary>
        public static BigInteger ParseUserAmount(string text)
        {
            if (string.IsNullOrEmpty(text)) return BigInteger.Zero;
            text = text.Trim().ToLowerInvariant().Replace(",", "").Replace("_", "");

            double mult = 1;
            if (text.EndsWith("k")) { mult = 1e3; text = text.Substring(0, text.Length - 1); }
            else if (text.EndsWith("m")) { mult = 1e6; text = text.Substring(0, text.Length - 1); }
            else if (text.EndsWith("b")) { mult = 1e9; text = text.Substring(0, text.Length - 1); }
            else if (text.EndsWith("t")) { mult = 1e12; text = text.Substring(0, text.Length - 1); }

            if (text.Contains("e") || mult != 1 || text.Contains("."))
            {
                if (double.TryParse(text, out var d))
                    return new BigInteger(d * mult);
            }
            if (BigInteger.TryParse(text, out var bi)) return bi;
            return BigInteger.Zero;
        }

        /// <summary>
        /// Convert a BigInteger into an object of <paramref name="target"/> type, trying the
        /// game's own BigInt conversions (ctor / Parse / implicit-or-explicit op) before falling
        /// back to long/int.
        /// </summary>
        public static object ToTargetType(BigInteger value, Type target)
        {
            if (target == null) return value;

            if (target == typeof(BigInteger)) return value;
            if (target == typeof(long) || target == typeof(ulong)) return (long)Clamp(value, long.MinValue, long.MaxValue);
            if (target == typeof(int) || target == typeof(uint)) return (int)Clamp(value, int.MinValue, int.MaxValue);
            if (target == typeof(double)) return (double)value;
            if (target == typeof(float)) return (float)value;
            if (target == typeof(string)) return value.ToString();

            // Custom BigInt type from the game: try string ctor, then Parse, then long/string ctor.
            try
            {
                var s = value.ToString();
                var strCtor = target.GetConstructor(new[] { typeof(string) });
                if (strCtor != null) return strCtor.Invoke(new object[] { s });

                var parse = target.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(string) }, null);
                if (parse != null) return parse.Invoke(null, new object[] { s });

                long l = (long)Clamp(value, long.MinValue, long.MaxValue);
                var longCtor = target.GetConstructor(new[] { typeof(long) });
                if (longCtor != null) return longCtor.Invoke(new object[] { l });

                // implicit/explicit conversion operator from long.
                var op = target.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => (m.Name == "op_Implicit" || m.Name == "op_Explicit")
                        && m.ReturnType == target
                        && m.GetParameters().Length == 1
                        && (m.GetParameters()[0].ParameterType == typeof(long)
                            || m.GetParameters()[0].ParameterType == typeof(string)));
                if (op != null)
                {
                    var pt = op.GetParameters()[0].ParameterType;
                    return op.Invoke(null, new object[] { pt == typeof(string) ? (object)s : l });
                }
            }
            catch { }

            return value; // last resort; caller may still fail, surfaced as status text.
        }

        private static BigInteger Clamp(BigInteger v, long min, long max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
