using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.ExtensionMethods.Skins;
public class RngSkin : Skin<RandomNumberGenerator>
{
    public RngSkin(RandomNumberGenerator body) : base(body) { }

    // Generate a random integer in the range [0, int.MaxValue)
    public int Next()
    {
        byte[] bytes = new byte[4];
        this.Body.GetBytes(bytes);
        return BitConverter.ToInt32(bytes, 0) & int.MaxValue; // Ensure non-negative
    }

    public int Next(int maxValue) => Next() % maxValue;

    /// <summary>
    /// Randomly return the ceiling or floor of numWithFraction based on the fraction
    /// </summary>
    public int Wobble(double numWithFraction)
    {
        int floorInt = (int)Math.Floor(numWithFraction);
        double fraction = numWithFraction - floorInt;
        if (NextDouble() < fraction) return floorInt;
        return floorInt + 1;
    }

    public void NextBytes(byte[] bytes)
    {
        this.Body.GetBytes(bytes);
    }

    public byte[] NextBytes(int num)
    {
        byte[] bytes = new byte[num];
        NextBytes(bytes);
        return bytes;
    }


    // Generate a random integer in the range [minValue, maxValue)
    public int Next(int minValue, int maxValue)
    {
        if (minValue >= maxValue)
            throw new ArgumentOutOfRangeException(nameof(minValue), "minValue must be less than maxValue.");
        int range = maxValue - minValue;
        return minValue + Next() % range;
    }

    // Generate a random double in the range [0.0, 1.0)
    public double NextDouble()
    {
        byte[] bytes = new byte[8];
        this.Body.GetBytes(bytes);
        ulong randomValue = BitConverter.ToUInt64(bytes, 0) & (1UL << 53) - 1; // 53-bit precision
        return randomValue / (double)(1UL << 53);
    }


    /// <summary>
    /// generate a random decimal in [0,1) with accurate to the specified digit
    /// </summary>
    /// <param name="digits"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentOutOfRangeException">if digit<=0 or >=28</exception>
    public decimal NextDecimal(int digits = 10)
    {
        if (digits <= 0 || digits >= 28)
            throw new ArgumentOutOfRangeException(nameof(digits), "Digits must be between 0 and 27.");

        // Calculate the scale factor (10^digits)
        BigInteger scaleFactor = BigInteger.Pow(10, digits);

        // Generate a random 128-bit integer
        byte[] bytes = new byte[16]; // 128 bits
        this.Body.GetBytes(bytes);

        // Convert to an unsigned 128-bit integer
        BigInteger randomValue = new BigInteger(bytes, isUnsigned: true);

        // Scale down to the range [0, scaleFactor)
        BigInteger result = randomValue % scaleFactor;

        // Convert to decimal and divide by scaleFactor to get [0.0, 1.0)
        return (decimal)result / (decimal)scaleFactor;
    }
    public void Shuffle<T>(IList<T> list)
    {
        // Fisher-Yates shuffle algorithm
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Next(i + 1); // Random index in range [0, i]
            if (i != j) (list[i], list[j]) = (list[j], list[i]); // Swap elements
        }
    }
    public T RandomSelect<T>(IList<T> list) => list[Next(list.Count)];
    public T RandomPopout<T>(IList<T> list) 
    {
        int pos = Next(list.Count);
        T item = list[pos];
        list.RemoveAt(pos);
        return item;
    }

    public (T MatchItem, int Index) FindRandomMatch<T>(IList<T> list, Predicate<T> isMatch, int startIndex = 0, int count = -1)
    {
        if (count == -1) count = list.Count;
        // Filter indices that match the condition
        List<int> matchingIndices = new();
        for (int i = startIndex; i < count; i++)
        {
            if (isMatch(list[i]))
            {
                matchingIndices.Add(i);
            }
        }

        // If no matching indices, return -1
        if (matchingIndices.Count == 0) return (default,-1);

        // Randomly select an index from the matching indices
        int randomIndex = Next(matchingIndices.Count);
        int matchIndex = matchingIndices[randomIndex];
        return (list[matchIndex], matchIndex);
    }
    public (T SelectedItem, int Index) RandomSelectByWeightLadder<T>(IList<T> items, List<double> weightLadder)
    {
        if (items.Count == 0) return (default,-1);
        int pos = RandomIndexByWeightLadder(weightLadder);
        return (items[pos],pos);
    }
    public int RandomIndexByWeightLadder(List<double> weightLadder)
    {
        if (weightLadder.Count == 0) return -1;
        int pos = weightLadder.BinarySearch(NextDouble() * weightLadder[weightLadder.Count - 1]);
        if (pos<0) pos = -pos - 1;
        return pos;
    }

    public static List<double> GetWeightLadder(IList<double>weights)
    {
        List<double> weightLadder;
        double cumWeight = 0;
        weightLadder = new(weights.Count);
        for (int i = 0; i<weights.Count; i++)
        {
            cumWeight += weights[i];
            weightLadder.Add(cumWeight);
        }
        return weightLadder;
    }

    public static List<double>GetWeightLadder<T>(IList<T> items, Func<T, double> getWeight)
    {
        List<double> weightLadder;
        double cumWeight = 0;
        weightLadder = new(items.Count);
        foreach (var item in items)
        {
            cumWeight += getWeight(item);
            weightLadder.Add(cumWeight);
        }
        return weightLadder;
    }

    public (T SelectedItem, int Index) RandomSelectByWeight<T>(IList<T> items, Func<T, double> getWeight)
    {
        List<double> weightLadder = GetWeightLadder(items, getWeight); 
        return RandomSelectByWeightLadder(items, weightLadder);
    }
    public int RandomIndexByWeight(List<double>weights)
    {
        List<double> weightLadder = GetWeightLadder(weights);
        return RandomIndexByWeightLadder(weightLadder);
    }

}
