using System;
using System.Globalization;

namespace SabberStoneCore.Loader
{
    public readonly struct PatchVersion : IComparable<PatchVersion>, IEquatable<PatchVersion>
    {
        public static readonly PatchVersion Zero = new PatchVersion(0, 0);

        public int Major { get; }
        public int Minor { get; }
        public int Build { get; }
        public int Revision { get; }

        public PatchVersion(int major, int minor, int build = 0, int revision = 0)
        {
            Major = major;
            Minor = minor;
            Build = build;
            Revision = revision;
        }

        public static bool TryParse(string text, out PatchVersion version)
        {
            version = default;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            var nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0 || part.Length > 9 || (part.Length > 1 && part[0] == '0')) return false;
                for (int j = 0; j < part.Length; j++)
                    if (part[j] < '0' || part[j] > '9') return false;
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return false;
            }
            version = new PatchVersion(nums[0], nums[1], nums[2], nums[3]);
            return true;
        }

        public static PatchVersion Parse(string text)
        {
            if (!TryParse(text, out var v))
                throw new FormatException("Invalid retail patch version: " + text);
            return v;
        }

        public int CompareTo(PatchVersion other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0) return c;
            c = Minor.CompareTo(other.Minor);
            if (c != 0) return c;
            c = Build.CompareTo(other.Build);
            if (c != 0) return c;
            return Revision.CompareTo(other.Revision);
        }

        public bool Equals(PatchVersion other) => CompareTo(other) == 0;
        public override bool Equals(object obj) => obj is PatchVersion other && Equals(other);
        public override int GetHashCode() => unchecked((((Major * 397 ^ Minor) * 397 ^ Build) * 397) ^ Revision);
        public override string ToString() => Revision != 0 ? $"{Major}.{Minor}.{Build}.{Revision}" : $"{Major}.{Minor}.{Build}";

        public static bool operator ==(PatchVersion a, PatchVersion b) => a.CompareTo(b) == 0;
        public static bool operator !=(PatchVersion a, PatchVersion b) => a.CompareTo(b) != 0;
        public static bool operator <(PatchVersion a, PatchVersion b) => a.CompareTo(b) < 0;
        public static bool operator <=(PatchVersion a, PatchVersion b) => a.CompareTo(b) <= 0;
        public static bool operator >(PatchVersion a, PatchVersion b) => a.CompareTo(b) > 0;
        public static bool operator >=(PatchVersion a, PatchVersion b) => a.CompareTo(b) >= 0;
    }
}
