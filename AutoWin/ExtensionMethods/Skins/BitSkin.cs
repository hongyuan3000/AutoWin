using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
namespace AutoWin.ExtensionMethods.Skins;

public ref struct BitSkin<T> where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
{
    private ref T _x;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public BitSkin(ref T value) => _x = ref value;

    public ref T Body => ref _x;

    // ---- width helpers (pick ONE of the three) ----

    // (A) Property with the attribute on the GETTER (valid)
    public static int Width
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Unsafe.SizeOf<T>() * 8;
    }

    //// (B) Or: tiny static method
    //[MethodImpl(MethodImplOptions.AggressiveInlining)]
    //public static int GetWidth() => Unsafe.SizeOf<T>() * 8;

    //// (C) Or: static readonly field (initialized per closed T)
    //private static readonly int s_width = Unsafe.SizeOf<T>() * 8;
    //public static int Width => s_width;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void ValidateBitPos(int pos)
    {
        if ((uint)pos >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(pos));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void ValidateRange(int pos, int count)
    {
        int w = Width;
        if (pos < 0 || count < 0 || pos + count > w)
            throw new ArgumentOutOfRangeException();
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static T MaskLow(int count)
    {
        if (count <= 0) return T.Zero;

        int w = Unsafe.SizeOf<T>() * 8;
        if (count >= w) return ~T.Zero;            // all ones for both signed/unsigned

        return (T.One << count) - T.One;           // safe because count < w
    }


    // ---- instance bit ops ----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool GetBit(int pos)
    {
        ValidateBitPos(pos);
        T mask = T.One << pos;
        return (_x & mask) != T.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetBit(int pos, bool value)
    {
        ValidateBitPos(pos);
        T mask = T.One << pos;
        _x = value ? _x | mask : _x & ~mask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ToggleBit(int pos)
    {
        ValidateBitPos(pos);
        _x ^= T.One << pos;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T GetBitRange(int pos, int count)
    {
        ValidateRange(pos, count);
        if (count == 0) return T.Zero;
        T mask = MaskLow(count);
        return _x >> pos & mask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetBitRange(int pos, int count, T value)
    {
        ValidateRange(pos, count);
        if (count == 0) return;
        T mask = MaskLow(count);
        value &= mask;
        _x = _x & ~(mask << pos) | value << pos;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool AreBitsSet(int pos, int count)
    {
        ValidateRange(pos, count);
        if (count == 0) return true;
        T mask = MaskLow(count);
        return (_x >> pos & mask) == mask;
    }

    /// <summary>
    /// Full-width hex (two's-complement bytes), grouped every <paramref name="groupSize"/> characters.
    /// Default groups by bytes (8 characters) using "_".
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string ToHexString(int groupSize = 8, string separator = "_")
    {
        if (groupSize <= 0) throw new ArgumentOutOfRangeException(nameof(groupSize));
        separator ??= string.Empty;

        int byteCount = Unsafe.SizeOf<T>();
        Span<byte> bytes = stackalloc byte[byteCount];
        _x.TryWriteLittleEndian(bytes, out _);

        int totalNibbles = byteCount * 2; // 2 hex digits per byte
        int groups = (totalNibbles + groupSize - 1) / groupSize;
        int separators = Math.Max(0, groups - 1);
        int resultLen = totalNibbles + separators * separator.Length;

        StringBuilder sb = new StringBuilder(resultLen);

        int nibbleCounter = 0;
        for (int b = byteCount - 1; b >= 0; b--)
        {
            byte val = bytes[b];
            AppendHexNibble((byte)(val >> 4));
            AppendHexNibble((byte)(val & 0xF));
        }

        return sb.ToString();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void AppendHexNibble(byte nibble)
        {
            char c = (char)(nibble < 10 ? ('0' + nibble) : ('A' + (nibble - 10)));
            sb.Append(c);
            nibbleCounter++;

            if (nibbleCounter < totalNibbles && (nibbleCounter % groupSize) == 0)
                sb.Append(separator);
        }
    }
    /// <summary>
    /// Full-width binary (two's-complement bytes), grouped every <paramref name="groupSize"/> bits.
    /// Default groups by bytes (8 bits) using "_".
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string ToBinString(int groupSize = 8, string separator = "_")
    {
        if (groupSize <= 0) throw new ArgumentOutOfRangeException(nameof(groupSize));
        separator ??= string.Empty;

        int byteCount = Unsafe.SizeOf<T>();
        Span<byte> bytes = stackalloc byte[byteCount];
        _x.TryWriteLittleEndian(bytes, out _); // two's-complement, little-endian

        int totalBits = byteCount * 8;
        int groups = (totalBits + groupSize - 1) / groupSize;
        int separators = Math.Max(0, groups - 1);
        int resultLen = totalBits + separators * separator.Length;

        StringBuilder sb = new StringBuilder(resultLen);

        int bitCounter = 0;
        for (int b = byteCount - 1; b >= 0; b--)
        {
            byte val = bytes[b];
            for (int bit = 7; bit >= 0; bit--)
            {
                sb.Append(((val >> bit) & 1) != 0 ? '1' : '0');
                bitCounter++;

                if (bitCounter < totalBits && (bitCounter % groupSize) == 0)
                    sb.Append(separator);
            }
        }

        return sb.ToString();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte[] GetBytes(bool littleEndian = true)
    {
        int size = Unsafe.SizeOf<T>();
        byte[] result = new byte[size];
        // Write value in machine-endian, then normalize to requested endianness.
        Span<byte> tmp = result.AsSpan();                // reuse result as temp buffer
        MemoryMarshal.Write(tmp, in this.Body);             // writes using machine endianness
        if (BitConverter.IsLittleEndian != littleEndian) // if host != requested, reverse
            tmp.Reverse();
        return result;
    }

    /// <summary>
    /// If there is enough bytes, return new T with littleEndian; Otherwise set the low bytes
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T FromLowBytes(ReadOnlySpan<byte> bytes)
    {
        int size = Unsafe.SizeOf<T>();
        if (bytes.Length < size)
        {
            byte[] bs = this.GetBytes();
            for (int i = 0; i<bytes.Length; i++) bs[i] = bytes[i];
            bytes = bs;
        }    

        // Copy the exact slice we need, fix endianness if necessary, then read as machine-endian.
        Span<byte> tmp = size <= 64 ? stackalloc byte[size] : new byte[size];
        bytes.Slice(0, size).CopyTo(tmp);
        return MemoryMarshal.Read<T>(tmp); // read in machine endianness
    }

    /// <summary>
    /// Constructs a <typeparamref name="T"/> from the first sizeof(T) bytes of <paramref name="bytes"/>.
    /// Interprets the input bytes as little-endian by default (set <paramref name="littleEndian"/> as needed).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T FromBytes(ReadOnlySpan<byte> bytes, bool littleEndian = true)
    {
        int size = Unsafe.SizeOf<T>();
        if (bytes.Length < size)
            throw new ArgumentException($"Need at least {size} bytes for {typeof(T).Name}.", nameof(bytes));

        // Copy the exact slice we need, fix endianness if necessary, then read as machine-endian.
        Span<byte> tmp = size <= 64 ? stackalloc byte[size] : new byte[size];
        bytes.Slice(0, size).CopyTo(tmp);
        if (BitConverter.IsLittleEndian != littleEndian)
            tmp.Reverse();

        return MemoryMarshal.Read<T>(tmp); // read in machine endianness
    }
}
