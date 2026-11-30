using System;
using System.Collections;
using System.Collections.Generic;
using MiniIT.Utils;

namespace MiniIT.Snipe.Api
{
	internal static class UserAttributeValueSnapshot
	{
		internal static bool AreEqual(object oldValue, ListContentHash? oldHash, object value, ListContentHash? hash)
		{
			if (oldHash.HasValue && hash.HasValue)
			{
				return oldValue.GetType() == value.GetType() && oldHash.Value.Equals(hash.Value);
			}

			if (oldValue == null && hash.HasValue)
			{
				return hash.Value.IsEmpty;
			}

			if (value == null && oldHash.HasValue)
			{
				return oldHash.Value.IsEmpty;
			}

			return SnipeApiUserAttribute.AreEqual(oldValue, value);
		}

		// Only request payloads need a full copy while they are waiting to be sent or confirmed.
		internal static object CopyForRequest(object value)
		{
			switch (value)
			{
				case Array array when array.Rank == 1 && (array.GetType().GetElementType().IsValueType || array is string[]):
					return array.Clone();
				case List<int> ints:
					return new List<int>(ints);
				case List<uint> uints:
					return new List<uint>(uints);
				case List<byte> bytes:
					return new List<byte>(bytes);
				case List<sbyte> sbytes:
					return new List<sbyte>(sbytes);
				case List<short> shorts:
					return new List<short>(shorts);
				case List<ushort> ushorts:
					return new List<ushort>(ushorts);
				case List<long> longs:
					return new List<long>(longs);
				case List<ulong> ulongs:
					return new List<ulong>(ulongs);
				case List<float> floats:
					return new List<float>(floats);
				case List<double> doubles:
					return new List<double>(doubles);
				case List<decimal> decimals:
					return new List<decimal>(decimals);
				case List<bool> bools:
					return new List<bool>(bools);
				case List<char> characters:
					return new List<char>(characters);
				case List<string> strings:
					return new List<string>(strings);
				case IList list:
				{
					var copy = new List<object>(list.Count);
					foreach (object item in list)
					{
						copy.Add(CopyForRequest(item));
					}
					return copy;
				}
				case IDictionary map:
				{
					Type type = map.GetType();
					IDictionary copy = type.IsGenericType && type.GetGenericArguments()[0] == typeof(string)
						? new Dictionary<string, object>(map.Count)
						: new Dictionary<object, object>(map.Count);
					foreach (DictionaryEntry entry in map)
					{
						copy.Add(entry.Key, CopyForRequest(entry.Value));
					}
					return copy;
				}
				default:
					return value;
			}
		}
	}
}
