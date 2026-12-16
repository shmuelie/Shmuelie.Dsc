using System.Globalization;
using System.Text.Json;

namespace Shmuelie.Dsc.Json.Serialization;

/// <summary>
/// Provides NativeAOT-safe structural equality and hash-code helpers for DSC models, collections, dictionaries, and <see cref="JsonElement"/> values.
/// </summary>
public static class DscEquality
{
    private const int JsonNullHash = 0x5A3E7B19;

    /// <summary>
    /// Compares two <see cref="JsonElement"/> values using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left JSON element.</param>
    /// <param name="right">The right JSON element.</param>
    /// <returns><see langword="true"/> if both elements are semantically equal; otherwise, <see langword="false"/>.</returns>
    public static bool JsonElementEquals(JsonElement left, JsonElement right)
    {
        if (left.ValueKind == JsonValueKind.Undefined && right.ValueKind == JsonValueKind.Undefined)
        {
            return true;
        }

        if (left.ValueKind == JsonValueKind.Undefined || right.ValueKind == JsonValueKind.Undefined)
        {
            return false;
        }

        return JsonElement.DeepEquals(left, right);
    }

    /// <summary>
    /// Compares two nullable <see cref="JsonElement"/> values using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left nullable JSON element.</param>
    /// <param name="right">The right nullable JSON element.</param>
    /// <returns><see langword="true"/> if both values are null or semantically equal; otherwise, <see langword="false"/>.</returns>
    public static bool NullableJsonElementEquals(JsonElement? left, JsonElement? right)
    {
        if (!left.HasValue && !right.HasValue)
        {
            return true;
        }

        if (!left.HasValue || !right.HasValue)
        {
            return false;
        }

        return JsonElementEquals(left.Value, right.Value);
    }

    /// <summary>
    /// Computes a hash code consistent with <see cref="JsonElementEquals(JsonElement, JsonElement)"/>.
    /// </summary>
    /// <param name="element">The JSON element to hash.</param>
    /// <returns>A structural hash code for <paramref name="element"/>.</returns>
    public static int GetJsonElementHashCode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Undefined:
                return 0;
            case JsonValueKind.Null:
                return JsonNullHash;
            case JsonValueKind.True:
                return true.GetHashCode();
            case JsonValueKind.False:
                return false.GetHashCode();
            case JsonValueKind.String:
                return StringComparer.Ordinal.GetHashCode(element.GetString() ?? string.Empty);
            case JsonValueKind.Number:
                return GetJsonNumberHashCode(element.GetRawText());
            case JsonValueKind.Array:
                {
                    HashCode hash = new();
                    hash.Add((int)JsonValueKind.Array);
                    foreach (JsonElement item in element.EnumerateArray())
                    {
                        hash.Add(GetJsonElementHashCode(item));
                    }

                    return hash.ToHashCode();
                }
            case JsonValueKind.Object:
                {
                    int count = 0;
                    int xorHash = 0;
                    foreach (JsonProperty property in element.EnumerateObject())
                    {
                        count++;
                        xorHash ^= HashCode.Combine(
                            StringComparer.Ordinal.GetHashCode(property.Name),
                            GetJsonElementHashCode(property.Value));
                    }

                    return HashCode.Combine((int)JsonValueKind.Object, count, xorHash);
                }
            default:
                return StringComparer.Ordinal.GetHashCode(element.GetRawText());
        }
    }

    /// <summary>
    /// Computes a hash code consistent with <see cref="NullableJsonElementEquals(JsonElement?, JsonElement?)"/>.
    /// </summary>
    /// <param name="element">The nullable JSON element to hash.</param>
    /// <returns>A structural hash code for <paramref name="element"/>.</returns>
    public static int GetNullableJsonElementHashCode(JsonElement? element)
    {
        return element.HasValue ? HashCode.Combine(true, GetJsonElementHashCode(element.Value)) : 0;
    }

    /// <summary>
    /// Compares two ordered lists using element equality.
    /// </summary>
    /// <typeparam name="T">The list element type.</typeparam>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have equal elements in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool SequenceEquals<T>(IReadOnlyList<T>? left, IReadOnlyList<T>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        for (int i = 0; i < left.Count; i++)
        {
            if (!comparer.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list.
    /// </summary>
    /// <typeparam name="T">The list element type.</typeparam>
    /// <param name="items">The list to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetSequenceHashCode<T>(IReadOnlyList<T>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        for (int i = 0; i < items.Count; i++)
        {
            T item = items[i];
            hash.Add(item is null ? 0 : comparer.GetHashCode(item));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two ordered lists using a caller-supplied structural element equality predicate.
    /// </summary>
    /// <typeparam name="T">The list element type.</typeparam>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <param name="itemEquals">The equality predicate applied to corresponding elements.</param>
    /// <returns><see langword="true"/> if both lists are null or have equal elements in the same order; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="itemEquals"/> is <see langword="null"/>.</exception>
    public static bool SequenceEquals<T>(
        IReadOnlyList<T>? left,
        IReadOnlyList<T>? right,
        Func<T, T, bool> itemEquals)
    {
        ArgumentNullException.ThrowIfNull(itemEquals);

        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!itemEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list using a caller-supplied element hash function.
    /// </summary>
    /// <typeparam name="T">The list element type.</typeparam>
    /// <param name="items">The list to hash.</param>
    /// <param name="itemHashCode">The hash function applied to each element.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="itemHashCode"/> is <see langword="null"/>.</exception>
    public static int GetSequenceHashCode<T>(IReadOnlyList<T>? items, Func<T, int> itemHashCode)
    {
        ArgumentNullException.ThrowIfNull(itemHashCode);

        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(itemHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two ordered lists of <see cref="JsonElement"/> values using <see cref="JsonElementEquals(JsonElement, JsonElement)"/>.
    /// </summary>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have semantically equal elements in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool JsonSequenceEquals(IReadOnlyList<JsonElement>? left, IReadOnlyList<JsonElement>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!JsonElementEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list of <see cref="JsonElement"/> values.
    /// </summary>
    /// <param name="items">The list of JSON elements to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetJsonSequenceHashCode(IReadOnlyList<JsonElement>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(GetJsonElementHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two ordered lists of nullable <see cref="JsonElement"/> values using <see cref="NullableJsonElementEquals(JsonElement?, JsonElement?)"/>.
    /// </summary>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have semantically equal elements in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool NullableJsonSequenceEquals(IReadOnlyList<JsonElement?>? left, IReadOnlyList<JsonElement?>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!NullableJsonElementEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list of nullable <see cref="JsonElement"/> values.
    /// </summary>
    /// <param name="items">The list of nullable JSON elements to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetNullableJsonSequenceHashCode(IReadOnlyList<JsonElement?>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(GetNullableJsonElementHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two string-keyed dictionaries using ordinal key lookup and value equality.
    /// </summary>
    /// <typeparam name="TValue">The dictionary value type.</typeparam>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and equal values; otherwise, <see langword="false"/>.</returns>
    public static bool DictionaryEquals<TValue>(
        IReadOnlyDictionary<string, TValue>? left,
        IReadOnlyDictionary<string, TValue>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
        foreach ((string key, TValue leftValue) in left)
        {
            if (!right.TryGetValue(key, out TValue? rightValue) || !comparer.Equals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed dictionary.
    /// </summary>
    /// <typeparam name="TValue">The dictionary value type.</typeparam>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetDictionaryHashCode<TValue>(IReadOnlyDictionary<string, TValue>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        EqualityComparer<TValue> comparer = EqualityComparer<TValue>.Default;
        foreach ((string key, TValue value) in dictionary)
        {
            int keyHash = StringComparer.Ordinal.GetHashCode(key);
            int valueHash = value is null ? 0 : comparer.GetHashCode(value);
            xorHash ^= HashCode.Combine(keyHash, valueHash);
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two string-keyed dictionaries using ordinal key lookup and a caller-supplied structural value equality predicate.
    /// </summary>
    /// <typeparam name="TValue">The dictionary value type.</typeparam>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <param name="valueEquals">The equality predicate applied to matching-key values.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and equal values; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="valueEquals"/> is <see langword="null"/>.</exception>
    public static bool DictionaryEquals<TValue>(
        IReadOnlyDictionary<string, TValue>? left,
        IReadOnlyDictionary<string, TValue>? right,
        Func<TValue, TValue, bool> valueEquals)
    {
        ArgumentNullException.ThrowIfNull(valueEquals);

        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, TValue leftValue) in left)
        {
            if (!right.TryGetValue(key, out TValue? rightValue) || !valueEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed dictionary using a caller-supplied value hash function.
    /// </summary>
    /// <typeparam name="TValue">The dictionary value type.</typeparam>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <param name="valueHashCode">The hash function applied to each value.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="valueHashCode"/> is <see langword="null"/>.</exception>
    public static int GetDictionaryHashCode<TValue>(
        IReadOnlyDictionary<string, TValue>? dictionary,
        Func<TValue, int> valueHashCode)
    {
        ArgumentNullException.ThrowIfNull(valueHashCode);

        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, TValue value) in dictionary)
        {
            int keyHash = StringComparer.Ordinal.GetHashCode(key);
            xorHash ^= HashCode.Combine(keyHash, valueHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two string-keyed <see cref="JsonElement"/> dictionaries using semantic JSON value equality.
    /// </summary>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and semantically equal JSON values; otherwise, <see langword="false"/>.</returns>
    public static bool JsonDictionaryEquals(
        IReadOnlyDictionary<string, JsonElement>? left,
        IReadOnlyDictionary<string, JsonElement>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, JsonElement leftValue) in left)
        {
            if (!right.TryGetValue(key, out JsonElement rightValue) || !JsonElementEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed <see cref="JsonElement"/> dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetJsonDictionaryHashCode(IReadOnlyDictionary<string, JsonElement>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, JsonElement value) in dictionary)
        {
            xorHash ^= HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(key),
                GetJsonElementHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two string-keyed nullable <see cref="JsonElement"/> dictionaries using semantic JSON value equality.
    /// </summary>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and semantically equal JSON values; otherwise, <see langword="false"/>.</returns>
    public static bool NullableJsonDictionaryEquals(
        IReadOnlyDictionary<string, JsonElement?>? left,
        IReadOnlyDictionary<string, JsonElement?>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, JsonElement? leftValue) in left)
        {
            if (!right.TryGetValue(key, out JsonElement? rightValue) || !NullableJsonElementEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed nullable <see cref="JsonElement"/> dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetNullableJsonDictionaryHashCode(IReadOnlyDictionary<string, JsonElement?>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, JsonElement? value) in dictionary)
        {
            xorHash ^= HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(key),
                GetNullableJsonElementHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two ordered lists of nested lists using element equality.
    /// </summary>
    /// <typeparam name="TElement">The inner list element type.</typeparam>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have equal nested sequences in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool NestedSequenceEquals<TElement>(
        IReadOnlyList<IReadOnlyList<TElement>?>? left,
        IReadOnlyList<IReadOnlyList<TElement>?>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!SequenceEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list of nested lists.
    /// </summary>
    /// <typeparam name="TElement">The inner list element type.</typeparam>
    /// <param name="items">The outer list to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetNestedSequenceHashCode<TElement>(IReadOnlyList<IReadOnlyList<TElement>?>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(GetSequenceHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two ordered lists of nested <see cref="JsonElement"/> lists using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have semantically equal nested JSON sequences in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool JsonNestedSequenceEquals(
        IReadOnlyList<IReadOnlyList<JsonElement>?>? left,
        IReadOnlyList<IReadOnlyList<JsonElement>?>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!JsonSequenceEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list of nested <see cref="JsonElement"/> lists.
    /// </summary>
    /// <param name="items">The outer list to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetJsonNestedSequenceHashCode(IReadOnlyList<IReadOnlyList<JsonElement>?>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(GetJsonSequenceHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two ordered lists of nested nullable <see cref="JsonElement"/> lists using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left list.</param>
    /// <param name="right">The right list.</param>
    /// <returns><see langword="true"/> if both lists are null or have semantically equal nested JSON sequences in the same order; otherwise, <see langword="false"/>.</returns>
    public static bool NullableJsonNestedSequenceEquals(
        IReadOnlyList<IReadOnlyList<JsonElement?>?>? left,
        IReadOnlyList<IReadOnlyList<JsonElement?>?>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!NullableJsonSequenceEquals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-sensitive hash code for a list of nested nullable <see cref="JsonElement"/> lists.
    /// </summary>
    /// <param name="items">The outer list to hash.</param>
    /// <returns>A structural hash code for <paramref name="items"/>.</returns>
    public static int GetNullableJsonNestedSequenceHashCode(IReadOnlyList<IReadOnlyList<JsonElement?>?>? items)
    {
        if (items is null)
        {
            return 0;
        }

        HashCode hash = new();
        hash.Add(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            hash.Add(GetNullableJsonSequenceHashCode(items[i]));
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Compares two string-keyed dictionaries whose values are ordered lists using structural sequence equality.
    /// </summary>
    /// <typeparam name="TElement">The list element type.</typeparam>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and structurally equal lists; otherwise, <see langword="false"/>.</returns>
    public static bool SequenceDictionaryEquals<TElement>(
        IReadOnlyDictionary<string, IReadOnlyList<TElement>>? left,
        IReadOnlyDictionary<string, IReadOnlyList<TElement>>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, IReadOnlyList<TElement> leftValue) in left)
        {
            if (!right.TryGetValue(key, out IReadOnlyList<TElement>? rightValue) || !SequenceEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed dictionary whose values are ordered lists.
    /// </summary>
    /// <typeparam name="TElement">The list element type.</typeparam>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetSequenceDictionaryHashCode<TElement>(IReadOnlyDictionary<string, IReadOnlyList<TElement>>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, IReadOnlyList<TElement> value) in dictionary)
        {
            xorHash ^= HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(key),
                GetSequenceHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two string-keyed dictionaries whose values are lists of <see cref="JsonElement"/> using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and semantically equal JSON lists; otherwise, <see langword="false"/>.</returns>
    public static bool JsonSequenceDictionaryEquals(
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>? left,
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, IReadOnlyList<JsonElement> leftValue) in left)
        {
            if (!right.TryGetValue(key, out IReadOnlyList<JsonElement>? rightValue) || !JsonSequenceEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed dictionary whose values are lists of <see cref="JsonElement"/>.
    /// </summary>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetJsonSequenceDictionaryHashCode(IReadOnlyDictionary<string, IReadOnlyList<JsonElement>>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, IReadOnlyList<JsonElement> value) in dictionary)
        {
            xorHash ^= HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(key),
                GetJsonSequenceHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two string-keyed dictionaries whose values are lists of nullable <see cref="JsonElement"/> using semantic JSON equality.
    /// </summary>
    /// <param name="left">The left dictionary.</param>
    /// <param name="right">The right dictionary.</param>
    /// <returns><see langword="true"/> if both dictionaries are null or contain identical keys and semantically equal JSON lists; otherwise, <see langword="false"/>.</returns>
    public static bool NullableJsonSequenceDictionaryEquals(
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement?>>? left,
        IReadOnlyDictionary<string, IReadOnlyList<JsonElement?>>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach ((string key, IReadOnlyList<JsonElement?> leftValue) in left)
        {
            if (!right.TryGetValue(key, out IReadOnlyList<JsonElement?>? rightValue) || !NullableJsonSequenceEquals(leftValue, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Computes an order-insensitive hash code for a string-keyed dictionary whose values are lists of nullable <see cref="JsonElement"/>.
    /// </summary>
    /// <param name="dictionary">The dictionary to hash.</param>
    /// <returns>A structural hash code for <paramref name="dictionary"/>.</returns>
    public static int GetNullableJsonSequenceDictionaryHashCode(IReadOnlyDictionary<string, IReadOnlyList<JsonElement?>>? dictionary)
    {
        if (dictionary is null)
        {
            return 0;
        }

        int xorHash = 0;
        foreach ((string key, IReadOnlyList<JsonElement?> value) in dictionary)
        {
            xorHash ^= HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(key),
                GetNullableJsonSequenceHashCode(value));
        }

        return HashCode.Combine(dictionary.Count, xorHash);
    }

    /// <summary>
    /// Compares two generic values, applying semantic JSON equality when <typeparamref name="T"/> is <see cref="JsonElement"/>.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="left">The left value.</param>
    /// <param name="right">The right value.</param>
    /// <returns><see langword="true"/> if both values are equal; otherwise, <see langword="false"/>.</returns>
    public static bool ValueEquals<T>(T? left, T? right)
    {
        if (left is JsonElement leftElement && right is JsonElement rightElement)
        {
            return JsonElementEquals(leftElement, rightElement);
        }

        return EqualityComparer<T?>.Default.Equals(left, right);
    }

    /// <summary>
    /// Computes a hash code consistent with <see cref="ValueEquals{T}(T, T)"/>.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value to hash.</param>
    /// <returns>A structural hash code for <paramref name="value"/>.</returns>
    public static int GetValueHashCode<T>(T? value)
    {
        if (value is null)
        {
            return 0;
        }

        if (value is JsonElement element)
        {
            return HashCode.Combine(true, GetJsonElementHashCode(element));
        }

        return EqualityComparer<T>.Default.GetHashCode(value);
    }

    private static int GetJsonNumberHashCode(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return 0;
        }

        ReadOnlySpan<char> span = raw.AsSpan();
        bool isNegative = false;
        int index = 0;
        if (span[0] == '-')
        {
            isNegative = true;
            index++;
        }

        int expSeparator = span.IndexOfAny('e', 'E');
        ReadOnlySpan<char> mantissa = expSeparator >= 0 ? span[index..expSeparator] : span[index..];
        long exponent = 0;
        if (expSeparator >= 0)
        {
            ReadOnlySpan<char> expSpan = span[(expSeparator + 1)..];
            if (!long.TryParse(expSpan, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
            {
                return StringComparer.OrdinalIgnoreCase.GetHashCode(raw);
            }
        }

        int dotIndex = mantissa.IndexOf('.');
        ReadOnlySpan<char> intPart = dotIndex >= 0 ? mantissa[..dotIndex] : mantissa;
        ReadOnlySpan<char> fracPart = dotIndex >= 0 ? mantissa[(dotIndex + 1)..] : [];
        int totalDigits = intPart.Length + fracPart.Length;

        int firstNonZero = -1;
        for (int i = 0; i < totalDigits; i++)
        {
            char c = i < intPart.Length ? intPart[i] : fracPart[i - intPart.Length];
            if (c != '0')
            {
                firstNonZero = i;
                break;
            }
        }

        if (firstNonZero < 0)
        {
            return HashCode.Combine((int)JsonValueKind.Number, false, '0', 0L);
        }

        int lastNonZero = firstNonZero;
        for (int i = totalDigits - 1; i > firstNonZero; i--)
        {
            char c = i < intPart.Length ? intPart[i] : fracPart[i - intPart.Length];
            if (c != '0')
            {
                lastNonZero = i;
                break;
            }
        }

        int trailingZeros = totalDigits - 1 - lastNonZero;
        long normalizedExponent;
        try
        {
            checked
            {
                normalizedExponent = exponent - fracPart.Length + trailingZeros;
            }
        }
        catch (OverflowException)
        {
            return StringComparer.OrdinalIgnoreCase.GetHashCode(raw);
        }

        HashCode hash = new();
        hash.Add((int)JsonValueKind.Number);
        hash.Add(isNegative);
        hash.Add(normalizedExponent);
        for (int i = firstNonZero; i <= lastNonZero; i++)
        {
            char c = i < intPart.Length ? intPart[i] : fracPart[i - intPart.Length];
            hash.Add(c);
        }

        return hash.ToHashCode();
    }
}