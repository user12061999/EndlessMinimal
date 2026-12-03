using System;
using UnityEngine;

namespace BerserkIdle.Core
{
    /// <summary>
    /// Struct representing arbitrarily large floating point numbers (up to 10^(long.MaxValue)).
    /// Standardized for idle/incremental games: mantissa * 10^exponent.
    /// In normalized form: 1.0 <= |mantissa| < 10.0 (or mantissa == 0).
    /// </summary>
    [Serializable]
    public struct BigDouble : IEquatable<BigDouble>, IComparable<BigDouble>, IComparable
    {
        [SerializeField] public double mantissa;
        [SerializeField] public long exponent;

        public double Mantissa => mantissa;
        public long Exponent => exponent;

        public static readonly BigDouble Zero = new BigDouble(0.0, 0);
        public static readonly BigDouble One = new BigDouble(1.0, 0);

        public bool IsZero => mantissa == 0.0 || double.IsNaN(mantissa);
        public bool IsNegative => mantissa < 0.0;

        public BigDouble(double mantissa, long exponent)
        {
            this.mantissa = mantissa;
            this.exponent = exponent;
            Normalize(ref this.mantissa, ref this.exponent);
        }

        public BigDouble(double value)
        {
            this.mantissa = value;
            this.exponent = 0;
            Normalize(ref this.mantissa, ref this.exponent);
        }

        public BigDouble(long value)
        {
            this.mantissa = value;
            this.exponent = 0;
            Normalize(ref this.mantissa, ref this.exponent);
        }

        public static BigDouble FromValues(double mantissa, long exponent)
        {
            return new BigDouble(mantissa, exponent);
        }

        private static void Normalize(ref double m, ref long e)
        {
            if (double.IsNaN(m) || double.IsInfinity(m) || m == 0.0)
            {
                m = 0.0;
                e = 0;
                return;
            }

            double abs = Math.Abs(m);
            if (abs < 1e-100)
            {
                m = 0.0;
                e = 0;
                return;
            }

            if (abs >= 10.0 || abs < 1.0)
            {
                double log = Math.Floor(Math.Log10(abs));
                double factor = Math.Pow(10.0, log);
                m /= factor;
                e += (long)log;
            }

            // Fine adjustments to counter floating point edge rounding
            while (Math.Abs(m) >= 10.0)
            {
                m /= 10.0;
                e++;
            }

            while (Math.Abs(m) < 1.0 && m != 0.0)
            {
                m *= 10.0;
                e--;
            }
        }

        #region Operators

        public static implicit operator BigDouble(double value) => new BigDouble(value);
        public static implicit operator BigDouble(float value) => new BigDouble((double)value);
        public static implicit operator BigDouble(long value) => new BigDouble(value);
        public static implicit operator BigDouble(int value) => new BigDouble(value);

        public static explicit operator double(BigDouble value)
        {
            if (value.IsZero) return 0.0;
            if (value.exponent > 308) return value.IsNegative ? double.NegativeInfinity : double.PositiveInfinity;
            if (value.exponent < -308) return 0.0;
            return value.mantissa * Math.Pow(10.0, value.exponent);
        }

        public static explicit operator float(BigDouble value) => (float)(double)value;
        public static explicit operator long(BigDouble value) => (long)(double)value;
        public static explicit operator int(BigDouble value) => (int)(double)value;

        public static BigDouble operator -(BigDouble a)
        {
            return new BigDouble(-a.mantissa, a.exponent);
        }

        public static BigDouble operator +(BigDouble a, BigDouble b)
        {
            if (a.IsZero) return b;
            if (b.IsZero) return a;

            if (a.exponent < b.exponent)
            {
                var temp = a;
                a = b;
                b = temp;
            }

            long diff = a.exponent - b.exponent;
            if (diff >= 16)
            {
                return a; // b is insignificant compared to double precision
            }

            double newMantissa = a.mantissa + b.mantissa * Math.Pow(10.0, -diff);
            return new BigDouble(newMantissa, a.exponent);
        }

        public static BigDouble operator -(BigDouble a, BigDouble b)
        {
            if (b.IsZero) return a;
            if (a.IsZero) return -b;

            long diff = a.exponent - b.exponent;
            if (diff >= 16) return a;
            if (diff <= -16) return -b;

            if (diff >= 0)
            {
                double newMantissa = a.mantissa - b.mantissa * Math.Pow(10.0, -diff);
                return new BigDouble(newMantissa, a.exponent);
            }
            else
            {
                double newMantissa = a.mantissa * Math.Pow(10.0, diff) - b.mantissa;
                return new BigDouble(newMantissa, b.exponent);
            }
        }

        public static BigDouble operator *(BigDouble a, BigDouble b)
        {
            if (a.IsZero || b.IsZero) return Zero;
            return new BigDouble(a.mantissa * b.mantissa, a.exponent + b.exponent);
        }

        public static BigDouble operator /(BigDouble a, BigDouble b)
        {
            if (b.IsZero)
            {
                Debug.LogError("BigDouble: Division by zero!");
                return Zero;
            }
            if (a.IsZero) return Zero;

            return new BigDouble(a.mantissa / b.mantissa, a.exponent - b.exponent);
        }

        public static bool operator ==(BigDouble a, BigDouble b)
        {
            if (a.IsZero && b.IsZero) return true;
            return a.exponent == b.exponent && Math.Abs(a.mantissa - b.mantissa) < 1e-12;
        }

        public static bool operator !=(BigDouble a, BigDouble b) => !(a == b);

        public static bool operator <(BigDouble a, BigDouble b)
        {
            if (a.IsZero) return b.mantissa > 0.0;
            if (b.IsZero) return a.mantissa < 0.0;

            if (a.mantissa > 0.0 && b.mantissa < 0.0) return false;
            if (a.mantissa < 0.0 && b.mantissa > 0.0) return true;

            bool bothNegative = a.mantissa < 0.0;
            if (a.exponent != b.exponent)
            {
                return bothNegative ? a.exponent > b.exponent : a.exponent < b.exponent;
            }

            return a.mantissa < b.mantissa;
        }

        public static bool operator >(BigDouble a, BigDouble b) => b < a;
        public static bool operator <=(BigDouble a, BigDouble b) => !(a > b);
        public static bool operator >=(BigDouble a, BigDouble b) => !(a < b);

        #endregion

        #region Math Functions

        public static BigDouble Abs(BigDouble val)
        {
            return new BigDouble(Math.Abs(val.mantissa), val.exponent);
        }

        public static BigDouble Max(BigDouble a, BigDouble b) => a > b ? a : b;
        public static BigDouble Min(BigDouble a, BigDouble b) => a < b ? a : b;

        public static BigDouble Pow(BigDouble value, double power)
        {
            if (power == 0.0) return One;
            if (value.IsZero) return Zero;
            if (power == 1.0) return value;

            // log10(val^p) = p * log10(val) = p * (log10(mantissa) + exponent)
            double log = Math.Log10(Math.Abs(value.mantissa)) + value.exponent;
            double totalLog = log * power;
            long newExp = (long)Math.Floor(totalLog);
            double newMantissa = Math.Pow(10.0, totalLog - newExp);

            if (value.IsNegative && Math.Abs(power % 2.0) == 1.0)
            {
                newMantissa = -newMantissa;
            }

            return new BigDouble(newMantissa, newExp);
        }

        public static BigDouble Sqrt(BigDouble value)
        {
            if (value.IsNegative)
            {
                Debug.LogError("BigDouble.Sqrt: Cannot take square root of negative number");
                return Zero;
            }
            return Pow(value, 0.5);
        }

        public static BigDouble Floor(BigDouble val)
        {
            if (val.exponent < 0) return val.mantissa > 0 ? Zero : -One;
            if (val.exponent >= 16) return val;
            double actual = (double)val;
            return new BigDouble(Math.Floor(actual));
        }

        #endregion

        #region Interfaces & Comparison

        public bool Equals(BigDouble other) => this == other;

        public override bool Equals(object obj)
        {
            return obj is BigDouble other && Equals(other);
        }

        public override int GetHashCode()
        {
            if (IsZero) return 0;
            return HashCode.Combine(mantissa, exponent);
        }

        public int CompareTo(BigDouble other)
        {
            if (this < other) return -1;
            if (this > other) return 1;
            return 0;
        }

        public int CompareTo(object obj)
        {
            if (obj is BigDouble other) return CompareTo(other);
            throw new ArgumentException("Object is not a BigDouble");
        }

        #endregion

        #region Formatting

        public override string ToString()
        {
            return BigNumberFormatter.Format(this);
        }

        public string ToString(string format)
        {
            return BigNumberFormatter.Format(this, format);
        }

        public string ToFormattedString(int decimals = 2)
        {
            return BigNumberFormatter.Format(this, decimals);
        }

        #endregion
    }
}
