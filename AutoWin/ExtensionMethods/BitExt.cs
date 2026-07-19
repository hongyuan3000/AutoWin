//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using System.Threading.Tasks;

//namespace AutoWin.ExtensionMethods;
//public static class BitExt
//{
//    public static bool GetBit(this byte b, int pos) => (1 << pos & b) > 0;
//    public static void SetBit(ref this byte b, int pos, bool value)
//    {
//        if (value) b = (byte)(b | (1 << pos)); else b = (byte)(b & ~(1 << pos));
//    }
//    public static void ToggleBit(ref this byte b, int pos)
//    {
//        int mask = 1 << pos;
//        b = (byte)(b ^ mask);
//    }

//    public static bool GetBit(this UInt16 b, int pos) => ((UInt16)1 << pos & b) > 0;
//    public static void SetBit(ref this UInt16 b, int pos, bool value)
//    {
//        int b1 = b;
//        if (value) b1 |= (UInt16)1 << pos; else b1 = (UInt16)b & ~((UInt16)1 << pos);
//        b = (UInt16)b1;
//    }
//    public static void ToggleBit(ref this UInt16 b, int pos)
//    {
//        int mask = 1 << pos;
//        b = (UInt16)(b ^ mask);
//    }


//    public static bool GetBit(this UInt32 b, int pos) => ((UInt32)1 << pos & b) > 0;
//    public static void SetBit(ref this UInt32 b, int pos, bool value)
//    {
//        if (value) b |= (UInt32)1 << pos; else b = (UInt32)b & ~((UInt32)1 << pos);
//    }
//    public static void ToggleBit(ref this UInt32 b, int pos)
//    {
//        UInt32 mask = 1;
//        mask <<= pos;
//        b = (UInt32)(b ^ mask);
//    }

//    public static bool GetBit(this UInt64 b, int pos) => ((UInt64)1 << pos & b) > 0;
//    public static void SetBit(ref this UInt64 b, int pos, bool value)
//    {
//        if (value) b |= (UInt64)1 << pos; else b = (UInt64)b & ~((UInt64)1 << pos);
//    }
//    public static void ToggleBit(ref this UInt64 b, int pos)
//    {
//        UInt64 mask = 1;
//        mask <<= pos;
//        b = (UInt64)(b ^ mask);
//    }


//    public static bool GetBit(this UInt128 b, int pos) => ((UInt128)1 << pos & b) > 0;
//    public static void SetBit(ref this UInt128 b, int pos, bool value)
//    {
//        if (value) b |= (UInt128)1 << pos; else b = (UInt128)b & ~((UInt128)1 << pos);
//    }
//    public static void ToggleBit(ref this UInt128 b, int pos)
//    {
//        UInt128 mask = 1;
//        mask <<= pos;
//        b = (UInt128)(b ^ mask);
//    }


//    public static byte GetBitRange(this byte b, int pos, int count)
//    {
//        int mask = byte.MaxValue >> (8 - count);
//        return (byte)((b >> pos) & mask);
//    }
//    public static void SetBitRange(ref this byte b, int pos, int count, byte value)
//    {
//        value = value.GetBitRange(0, count);
//        int mask = byte.MaxValue >> (8 - count);
//        int b1 = b;
//        b1 &= ~(mask << pos);
//        b1 |= (value << pos);
//        b = (byte)b1;
//    }

//    public static UInt16 GetBitRange(this UInt16 b, int pos, int count)
//    {
//        int mask = UInt16.MaxValue >> (16 - count);
//        return (UInt16)((b >> pos) & mask);
//    }
//    public static void SetBitRange(ref this UInt16 b, int pos, int count, UInt16 value)
//    {
//        value = value.GetBitRange(0, count);
//        int mask = UInt16.MaxValue >> (16 - count);
//        int b1 = b;
//        b1 &= ~(mask << pos);
//        b1 |= (value << pos);
//        b = (UInt16)b1;
//    }
//    public static UInt32 GetBitRange(this UInt32 b, int pos, int count)
//    {
//        UInt32 mask = UInt32.MaxValue >> (32 - count);
//        return (b >> pos) & mask;
//    }
//    public static void SetBitRange(ref this UInt32 b, int pos, int count, UInt32 value)
//    {
//        value = value.GetBitRange(0, count);
//        UInt32 mask = UInt32.MaxValue >> (32 - count);
//        b &= ~(mask << pos);
//        b |= value << pos;
//    }

//    public static UInt64 GetBitRange(this UInt64 b, int pos, int count)
//    {
//        UInt64 mask = UInt64.MaxValue >> (64 - count);
//        return (b >> pos) & mask;
//    }
//    public static void SetBitRange(ref this UInt64 b, int pos, int count, UInt64 value)
//    {
//        value = value.GetBitRange(0, count);
//        UInt64 mask = UInt64.MaxValue >> (64 - count);
//        b &= ~(mask << pos);
//        b |= value << pos;
//    }
//    public static UInt128 GetBitRange(this UInt128 b, int pos, int count)
//    {
//        UInt128 mask = UInt128.MaxValue >> (128 - count);
//        return (b >> pos) & mask;
//    }
//    public static void SetBitRange(ref this UInt128 b, int pos, int count, UInt128 value)
//    {
//        value = value.GetBitRange(0, count);
//        UInt128 mask = UInt128.MaxValue >> (128 - count);
//        b &= ~(mask << pos);
//        b |= value << pos;
//    }

//    public static bool BitConj(this byte b, int pos, int count)
//    {
//        int mask = byte.MaxValue >> (8 - count);
//        return ((b >> pos) & mask) == mask;
//    }

//    public static bool BitConj(this UInt16 b, int pos, int count)
//    {
//        int mask = UInt16.MaxValue >> (16 - count);
//        return ((b >> pos) & mask) == mask;
//    }

//    public static bool BitConj(this uint b, int pos, int count)
//    {
//        uint mask = uint.MaxValue >> (32 - count);
//        return ((b >> pos) & mask) == mask;
//    }

//    public static bool BitConj(this UInt64 b, int pos, int count)
//    {
//        UInt64 mask = UInt64.MaxValue >> (64 - count);
//        return ((b >> pos) & mask) == mask;
//    }
//    public static bool BitConj(this UInt128 b, int pos, int count)
//    {
//        UInt128 mask = UInt128.MaxValue >> (128 - count);
//        return ((b >> pos) & mask) == mask;
//    }
//    //public static byte[] RotateBitsLeft(this byte[] bs, int count)
//    //{
//    //    int mod = 8 * bs.Length;
//    //    count %= mod;
//    //    if (count < 0) count += mod;
//    //    int byteShift = count / 8;
//    //    int bitShift = count % 8;
//    //    byte[] bsNew = new byte[bs.Length];
//    //    for (int i = 0; i < bs.Length; i++)
//    //    {
//    //        int newPos = (i + byteShift) % bs.Length;
//    //        bsNew[newPos] = bs[i];
//    //    }
//    //    byte tmp =(byte)(bsNew[0] << bitShift | bsNew[bsNew.Length -1] >> (8-bitShift));
//    //    for (int i = bsNew.Length - 1; i >= 1; i--)
//    //    {
//    //        bsNew[i] = (byte)(bsNew[i]<< bitShift | bs[i-1]>>(8-bitShift));
//    //    }
//    //    bsNew[0] = tmp;
//    //    return bsNew;
//    //}
//    //public static byte[] RotateBitsRight(this byte[] bs, int count) => RotateBitsLeft(bs, bs.Length * 8 - count);

//    public static void RotateLeft(this byte[] data, int bitCount)
//    {
//        if (data == null || data.Length == 0)
//            throw new ArgumentException("Data cannot be null or empty.");

//        int totalBits = data.Length * 8;
//        bitCount = ((bitCount % totalBits) + totalBits) % totalBits;
//        if (bitCount == 0) return;

//        byte[] temp = new byte[data.Length];

//        int byteShift = bitCount / 8;
//        int bitShift = bitCount % 8;

//        for (int i = 0; i < data.Length; i++)
//        {
//            int srcIndex1 = (i + byteShift) % data.Length;
//            int srcIndex2 = (srcIndex1 + 1) % data.Length;

//            byte b1 = data[srcIndex1];
//            byte b2 = data[srcIndex2];

//            temp[i] = (byte)((b1 << bitShift) | (b2 >> (8 - bitShift)));
//        }

//        Buffer.BlockCopy(temp, 0, data, 0, data.Length);
//    }

//    public static void RotateRight(this byte[] data, int bitCount)
//    {
//        if (data == null || data.Length == 0)
//            throw new ArgumentException("Data cannot be null or empty.");

//        int totalBits = data.Length * 8;
//        RotateLeft(data, totalBits - ((bitCount % totalBits) + totalBits) % totalBits);
//    }

//    /// <summary>
//    /// Most significant bit first
//    /// </summary>
//    public static void ToggleMSB(byte[] data, int startBit, int count)
//    {
//        if (data == null) throw new ArgumentNullException(nameof(data));
//        int totalBits = data.Length * 8;
//        if (startBit < 0 || count < 0 || startBit + count > totalBits)
//            throw new ArgumentOutOfRangeException();

//        // Handle leading bits
//        int leadingBits = 8 - (startBit % 8);
//        if (leadingBits > count) leadingBits = count;
//        for (int i = 0; i < leadingBits; i++)
//        {
//            int bit = startBit + i;
//            data[bit / 8] ^= (byte)(1 << (7 - (bit % 8)));
//        }

//        startBit += leadingBits;
//        count -= leadingBits;

//        // Handle full bytes
//        while (count >= 8)
//        {
//            data[startBit / 8] ^= 0xFF;
//            startBit += 8;
//            count -= 8;
//        }

//        // Handle trailing bits
//        for (int i = 0; i < count; i++)
//        {
//            int bit = startBit + i;
//            data[bit / 8] ^= (byte)(1 << (7 - (bit % 8)));
//        }
//    }

//    /// <summary>
//    /// Least significant bit first (Normal for PC).
//    /// </summary>
//    public static void Toggle(this byte[] data, int startBit, int count)
//    {
//        if (data == null) throw new ArgumentNullException(nameof(data));
//        int totalBits = data.Length * 8;
//        if (startBit < 0 || count < 0 || startBit + count > totalBits)
//            throw new ArgumentOutOfRangeException();

//        // Toggle leading bits (until aligned to byte boundary)
//        int leadingBits = (8 - (startBit % 8)) % 8;
//        if (leadingBits > count) leadingBits = count;

//        for (int i = 0; i < leadingBits; i++)
//        {
//            int bit = startBit + i;
//            int byteIndex = bit / 8;
//            int bitOffset = bit % 8; // LSB is bit 0
//            data[byteIndex] ^= (byte)(1 << bitOffset);
//        }

//        startBit += leadingBits;
//        count -= leadingBits;

//        // Toggle full bytes
//        while (count >= 8)
//        {
//            int byteIndex = startBit / 8;
//            data[byteIndex] ^= 0xFF;
//            startBit += 8;
//            count -= 8;
//        }

//        // Toggle trailing bits
//        for (int i = 0; i < count; i++)
//        {
//            int bit = startBit + i;
//            int byteIndex = bit / 8;
//            int bitOffset = bit % 8; // LSB is bit 0
//            data[byteIndex] ^= (byte)(1 << bitOffset);
//        }
//    }
//}

