using System;
using System.Runtime.CompilerServices;
namespace AutoWin.ExtensionMethods.Skins;

// Byte-array helpers moved off of extension-space into a static class.
// Call as: BitSkin.ToggleMSB(data, start, count) or BitSkin.ToggleLSB(...)
public class ByteArraySkin : Skin<byte[]>
{
    public ByteArraySkin(byte[] body) : base(body)
    {
    }

    /// <summary>Toggle bits in MSB-first numbering within the span [startBit, startBit+count).</summary>
    public void ToggleMSB(int startBit, int count)
    {
        int totalBits = this.Body.Length * 8;
        if (startBit < 0 || count < 0 || startBit + count > totalBits)
            throw new ArgumentOutOfRangeException();

        int leadingBits = (8 - startBit % 8) % 8;
        if (leadingBits > count) leadingBits = count;

        for (int i = 0; i < leadingBits; i++)
        {
            int bit = startBit + i;
            this.Body[bit / 8] ^= (byte)(1 << 7 - bit % 8);
        }

        startBit += leadingBits;
        count -= leadingBits;

        while (count >= 8)
        {
            this.Body[startBit / 8] ^= 0xFF;
            startBit += 8;
            count -= 8;
        }

        for (int i = 0; i < count; i++)
        {
            int bit = startBit + i;
            this.Body[bit / 8] ^= (byte)(1 << 7 - bit % 8);
        }
    }

    /// <summary>
    /// Circular left-rotate of the whole buffer by <paramref name="bitCount"/> bits.
    /// Example: [0b00000001, 0b00000000] RotateLeft(1) => [0b00000010, 0b00000000]
    /// </summary>
    public void RotateLeft(int bitCount)
    {
        if (Body is null) throw new ArgumentNullException(nameof(Body));
        int n = Body.Length;
        if (n == 0) return;

        int totalBits = n * 8;
        bitCount = Mod(bitCount, totalBits);
        if (bitCount == 0) return;

        int byteShift = bitCount / 8; // whole-byte component
        int bitShift = bitCount & 7; // 0..7

        // 1) Whole-byte rotate
        if (byteShift != 0)
        {
            byte[] tmp = new byte[byteShift];
            Array.Copy(Body, 0, tmp, 0, byteShift);
            Array.Copy(Body, byteShift, Body, 0, n - byteShift);
            Array.Copy(tmp, 0, Body, n - byteShift, byteShift);
        }

        // 2) Intra-byte rotate (carry from next byte)
        if (bitShift != 0)
        {
            byte[] src = (byte[])Body.Clone();
            int rs = 8 - bitShift;
            for (int i = 0; i < n; i++)
            {
                byte a = src[i];
                byte b = src[(i + 1) % n]; // neighbor to the right (next byte)
                Body[i] = (byte)((a << bitShift) | (b >> rs));
            }
        }

        static int Mod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }
    }

    /// <summary>
    /// Circular right-rotate of the whole buffer by <paramref name="bitCount"/> bits.
    /// Example: [0b00000010, 0b00000000] RotateRight(1) => [0b00000001, 0b00000000]
    /// </summary>
    public void RotateRight(int bitCount)
    {
        if (Body is null) throw new ArgumentNullException(nameof(Body));
        int n = Body.Length;
        if (n == 0) return;

        int totalBits = n * 8;
        bitCount = Mod(bitCount, totalBits);
        if (bitCount == 0) return;

        int byteShift = bitCount / 8;
        int bitShift = bitCount & 7;

        // 1) Whole-byte rotate
        if (byteShift != 0)
        {
            byte[] tmp = new byte[byteShift];
            Array.Copy(Body, n - byteShift, tmp, 0, byteShift);
            Array.Copy(Body, 0, Body, byteShift, n - byteShift);
            Array.Copy(tmp, 0, Body, 0, byteShift);
        }

        // 2) Intra-byte rotate (carry from previous byte)
        if (bitShift != 0)
        {
            byte[] src = (byte[])Body.Clone();
            int ls = 8 - bitShift;
            for (int i = 0; i < n; i++)
            {
                byte a = src[i];
                byte prev = src[(i - 1 + n) % n]; // neighbor to the left (previous byte)
                Body[i] = (byte)((a >> bitShift) | (prev << ls));
            }
        }

        static int Mod(int x, int m)
        {
            int r = x % m;
            return r < 0 ? r + m : r;
        }
    }


    /// <summary>Toggle bits in LSB-first numbering (normal PC bit order) within [startBit, startBit+count).</summary>
    public void Toggle(int startBit, int count)
    {
        int totalBits = this.Body.Length * 8;
        if (startBit < 0 || count < 0 || startBit + count > totalBits)
            throw new ArgumentOutOfRangeException();

        int leadingBits = (8 - startBit % 8) % 8;
        if (leadingBits > count) leadingBits = count;

        for (int i = 0; i < leadingBits; i++)
        {
            int bit = startBit + i;
            int byteIndex = bit / 8;
            int bitOffset = bit % 8; // LSB is bit 0
            this.Body[byteIndex] ^= (byte)(1 << bitOffset);
        }

        startBit += leadingBits;
        count -= leadingBits;

        while (count >= 8)
        {
            int byteIndex = startBit / 8;
            this.Body[byteIndex] ^= 0xFF;
            startBit += 8;
            count -= 8;
        }

        for (int i = 0; i < count; i++)
        {
            int bit = startBit + i;
            int byteIndex = bit / 8;
            int bitOffset = bit % 8;
            this.Body[byteIndex] ^= (byte)(1 << bitOffset);
        }
    }


    ///// <summary>
    ///// Toggles (XORs) a consecutive range of bits within the byte array, in-place.
    ///// Bits are numbered from 0 = least significant bit of bytes[0].
    ///// </summary>
    ///// <param name="Body">Target byte array (modified in-place).</param>
    ///// <param name="start">Starting bit index (0-based from LSB of bytes[0]).</param>
    ///// <param name="count">Number of bits to toggle.</param>
    //public void ToggleRange(int start, int count)
    //{
    //    if (Body is null)
    //        throw new ArgumentNullException(nameof(Body));
    //    if (start < 0 || count < 0)
    //        throw new ArgumentOutOfRangeException("start or count is negative.");

    //    int totalBits = Body.Length * 8;
    //    if (start + count > totalBits)
    //        throw new ArgumentOutOfRangeException(nameof(count), "Bit range exceeds array length.");

    //    int bitPos = start;
    //    int remaining = count;

    //    while (remaining > 0)
    //    {
    //        int byteIndex = bitPos >> 3;
    //        int bitOffset = bitPos & 7;

    //        // how many bits can we toggle within this byte
    //        int bitsHere = Math.Min(8 - bitOffset, remaining);

    //        // build mask for this segment
    //        byte mask = (byte)(((1 << bitsHere) - 1) << bitOffset);

    //        // toggle bits
    //        Body[byteIndex] ^= mask;

    //        // move on
    //        bitPos += bitsHere;
    //        remaining -= bitsHere;
    //    }
    //}
}