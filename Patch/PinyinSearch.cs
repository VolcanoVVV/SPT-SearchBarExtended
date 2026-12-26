using System;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace SearchBarExtended.Patch
{
	internal static class PinyinSearch
	{
		private const string LibraryFileName = "hyjiacan.py4n.dll";
		private const string ConverterTypeName = "hyjiacan.py4n.Pinyin4Net";
		private const string FormatTypeName = "hyjiacan.py4n.PinyinFormat";

		private static readonly Dictionary<string, PinyinIndex> _cache =
			new Dictionary<string, PinyinIndex>(StringComparer.Ordinal);
		private static readonly Dictionary<char, string> _syllableCache = new Dictionary<char, string>();

		private static Func<string, string> _convertText;
		private static Func<char, string> _convertCharacter;
		private static string _lastRawQuery;
		private static string _lastNormalizedQuery;
		private static bool _initializationAttempted;
		private static bool _available;
		private static bool _conversionErrorLogged;

		internal static bool Initialize()
		{
			if (_initializationAttempted)
			{
				return _available;
			}
			_initializationAttempted = true;

			try
			{
				Assembly library = FindOrLoadLibrary();
				Type converterType = library != null ? library.GetType(ConverterTypeName, false) : null;
				Type formatType = library != null ? library.GetType(FormatTypeName, false) : null;
				if (converterType == null || formatType == null)
				{
					throw new TypeLoadException("The pinyin converter types were not found.");
				}

				object withoutToneFormat = Enum.Parse(formatType, "WITHOUT_TONE");
				MethodInfo getPinyin = converterType.GetMethod(
					"GetPinyin",
					BindingFlags.Public | BindingFlags.Static,
					null,
					new[] { typeof(string), formatType },
					null);
				MethodInfo getFirstPinyin = converterType.GetMethod(
					"GetFirstPinyin",
					BindingFlags.Public | BindingFlags.Static,
					null,
					new[] { typeof(char), formatType },
					null);
				_available = getPinyin != null && getFirstPinyin != null;
				if (!_available)
				{
					throw new MissingMethodException("The expected pinyin conversion methods were not found.");
				}
				_convertText = CreateTextConverter(getPinyin, formatType, withoutToneFormat);
				_convertCharacter = CreateCharacterConverter(getFirstPinyin, formatType, withoutToneFormat);
				// Force the library's internal dictionary to initialize during plugin startup,
				// rather than on the first search keystroke.
				_convertText("拼音预热");

				SearchBarExtendedPlugin.LogInfo("Pinyin search library initialized: hyjiacan.pinyin4net 4.1.1.");
			}
			catch (Exception ex)
			{
				_available = false;
				SearchBarExtendedPlugin.LogError("Pinyin search is unavailable; normal text search will continue to work. " + ex);
			}

			return _available;
		}

		internal static bool Matches(string text, string query)
		{
			if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
			{
				return false;
			}
			if (text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
			int sourceStart;
			int sourceLength;
			return TryGetExtendedRange(text, query, out sourceStart, out sourceLength);
		}

		internal static bool HighlightEnabled =>
#if SPT_5_0_IL2CPP
			Settings.ExtendedHighlightEnabled;
#else
			Settings.IsPinyinResultHighlightEnabled;
#endif

		internal static bool TryGetExtendedRange(string text, string query, out int sourceStart, out int sourceLength)
		{
#if SPT_5_0_IL2CPP || SEARCH_TESTS
			if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(query) &&
				LanguageSearch.Match(text, query, out sourceStart, out sourceLength)) return true;
#endif
			return TryGetPinyinMatchRange(text, query, out sourceStart, out sourceLength);
		}

		internal static bool CanMatchPinyin(string query)
		{
			return Settings.IsPinyinSearchEnabled && !string.IsNullOrEmpty(query) && !ContainsCjk(query) &&
				GetNormalizedQuery(query).Length >= Settings.PinyinSearchMinimumLengthValue;
		}

		internal static bool TryGetPinyinMatchRange(string text, string query, out int sourceStart, out int sourceLength)
		{
			sourceStart = -1;
			sourceLength = 0;
			if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query) ||
				!Settings.IsPinyinSearchEnabled || ContainsCjk(query) || !ContainsCjk(text) || !Initialize())
			{
				return false;
			}

			string normalizedQuery = GetNormalizedQuery(query);
			if (normalizedQuery.Length < Settings.PinyinSearchMinimumLengthValue)
			{
				return false;
			}

			PinyinIndex index;
			if (!_cache.TryGetValue(text, out index))
			{
				index = BuildIndex(text);
				_cache[text] = index;
			}

			int match = index.FullPinyin.IndexOf(normalizedQuery, StringComparison.Ordinal);
			if (TryMapRange(index.FullSourceIndices, match, normalizedQuery.Length, out sourceStart, out sourceLength))
			{
				return true;
			}

			// Keep accepting the previous spelling (e.g. luxingjia) for ü syllables.
			if (index.LegacyPinyin != null && normalizedQuery.IndexOf('u') >= 0)
			{
				match = index.LegacyPinyin.IndexOf(normalizedQuery, StringComparison.Ordinal);
				if (TryMapRange(index.FullSourceIndices, match, normalizedQuery.Length, out sourceStart, out sourceLength))
					return true;
			}

			if (Settings.IsPinyinInitialSearchEnabled)
			{
				match = index.Initials.IndexOf(normalizedQuery, StringComparison.Ordinal);
				if (TryMapRange(index.InitialSourceIndices, match, normalizedQuery.Length, out sourceStart, out sourceLength))
				{
					return true;
				}
			}
			return false;
		}

		internal static void WarmText(string text)
		{
#if SPT_5_0_IL2CPP
			LanguageSearch.Warm(text);
#endif
			if (string.IsNullOrEmpty(text) || !ContainsCjk(text) || !Settings.IsPinyinSearchEnabled || !Initialize() ||
				_cache.ContainsKey(text))
			{
				return;
			}
			_cache[text] = BuildIndex(text);
		}

		internal static void ClearCache()
		{
			_cache.Clear();
			_lastRawQuery = null;
			_lastNormalizedQuery = null;
		}

		internal static void Shutdown()
		{
			_cache.Clear();
			_syllableCache.Clear();
			_convertText = null;
			_convertCharacter = null;
			_lastRawQuery = null;
			_lastNormalizedQuery = null;
			_available = false;
			_initializationAttempted = false;
			_conversionErrorLogged = false;
		}

		private static Assembly FindOrLoadLibrary()
		{
			Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
			for (int i = 0; i < loaded.Length; i++)
			{
				if (string.Equals(loaded[i].GetName().Name, "hyjiacan.py4n", StringComparison.OrdinalIgnoreCase))
				{
					return loaded[i];
				}
			}

			string[] candidates =
			{
				Path.Combine(Path.GetDirectoryName(typeof(PinyinSearch).Assembly.Location) ?? string.Empty, LibraryFileName)
			};
			for (int i = 0; i < candidates.Length; i++)
			{
				if (File.Exists(candidates[i]))
				{
					return Assembly.LoadFrom(candidates[i]);
				}
			}

			throw new FileNotFoundException("Required pinyin library was not found", LibraryFileName);
		}

		private static PinyinIndex BuildIndex(string text)
		{
			try
			{
				StringBuilder fullPinyin = new StringBuilder(text.Length * 3);
				StringBuilder initials = new StringBuilder();
				StringBuilder legacy = null;
				List<int> fullSourceIndices = new List<int>(text.Length * 3);
				List<int> initialSourceIndices = new List<int>(text.Length);
				for (int i = 0; i < text.Length; i++)
				{
					char character = text[i];
					string normalized;
					if (IsCjk(character))
					{
						if (!_syllableCache.TryGetValue(character, out normalized))
						{
							normalized = NormalizeLatin(_convertCharacter(character));
							_syllableCache[character] = normalized;
						}
					}
					else
					{
						normalized = NormalizeLatin(character.ToString());
					}

					for (int j = 0; j < normalized.Length; j++)
					{
						bool umlaut = normalized[j] == 'v' && IsCjk(character);
						if (umlaut && legacy == null) legacy = new StringBuilder(fullPinyin.ToString());
						if (legacy != null) legacy.Append(umlaut ? 'u' : normalized[j]);
						fullPinyin.Append(normalized[j]);
						fullSourceIndices.Add(i);
					}
					if (normalized.Length > 0)
					{
						if (IsCjk(character))
						{
							initials.Append(normalized[0]);
							initialSourceIndices.Add(i);
						}
						else
						{
							for (int j = 0; j < normalized.Length; j++)
							{
								initials.Append(normalized[j]);
								initialSourceIndices.Add(i);
							}
						}
					}
				}
				return new PinyinIndex(
					fullPinyin.ToString(),
					initials.ToString(),
					fullSourceIndices.ToArray(),
					initialSourceIndices.ToArray(),
					legacy == null ? null : legacy.ToString());
			}
			catch (Exception ex)
			{
				if (!_conversionErrorLogged)
				{
					_conversionErrorLogged = true;
					SearchBarExtendedPlugin.LogError("A pinyin index could not be generated; later conversion errors will be suppressed. " + ex);
				}
				return PinyinIndex.Empty;
			}
		}

		private static bool TryMapRange(int[] sourceIndices, int match, int matchLength, out int sourceStart, out int sourceLength)
		{
			sourceStart = -1;
			sourceLength = 0;
			if (sourceIndices == null || match < 0 || matchLength <= 0 || match + matchLength > sourceIndices.Length)
			{
				return false;
			}

			sourceStart = sourceIndices[match];
			int sourceEnd = sourceIndices[match + matchLength - 1];
			sourceLength = sourceEnd - sourceStart + 1;
			return sourceStart >= 0 && sourceLength > 0;
		}

		private static Func<string, string> CreateTextConverter(MethodInfo method, Type formatType, object format)
		{
			ParameterExpression text = Expression.Parameter(typeof(string), "text");
			MethodCallExpression call = Expression.Call(method, text, Expression.Constant(format, formatType));
			return Expression.Lambda<Func<string, string>>(call, text).Compile();
		}

		private static Func<char, string> CreateCharacterConverter(MethodInfo method, Type formatType, object format)
		{
			ParameterExpression character = Expression.Parameter(typeof(char), "character");
			MethodCallExpression call = Expression.Call(method, character, Expression.Constant(format, formatType));
			return Expression.Lambda<Func<char, string>>(call, character).Compile();
		}

		private static string GetNormalizedQuery(string query)
		{
			if (string.Equals(query, _lastRawQuery, StringComparison.Ordinal))
			{
				return _lastNormalizedQuery ?? string.Empty;
			}
			_lastRawQuery = query;
			_lastNormalizedQuery = NormalizeLatin(query);
			return _lastNormalizedQuery;
		}

		private static string NormalizeLatin(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return string.Empty;
			}
			StringBuilder builder = new StringBuilder(value.Length);
			for (int i = 0; i < value.Length; i++)
			{
				char character = char.ToLowerInvariant(value[i]);
				if ((character >= 'a' && character <= 'z') || (character >= '0' && character <= '9'))
				{
					builder.Append(character);
				}
				else if (character == ':' && i > 0 && char.ToLowerInvariant(value[i - 1]) == 'u')
				{
					// py4n spells ü as u: in its default toneless format.
					builder[builder.Length - 1] = 'v';
				}
				else if (character == 'ü')
				{
					builder.Append('v');
				}
			}
			return builder.ToString();
		}

		private static bool ContainsCjk(string value)
		{
			for (int i = 0; i < value.Length; i++)
			{
				if (IsCjk(value[i])) return true;
			}
			return false;
		}

		private static bool IsCjk(char value)
		{
			return (value >= '\u3400' && value <= '\u4DBF') ||
				(value >= '\u4E00' && value <= '\u9FFF') ||
				(value >= '\uF900' && value <= '\uFAFF');
		}

		private struct PinyinIndex
		{
			internal static readonly PinyinIndex Empty = new PinyinIndex(
				string.Empty,
				string.Empty,
				new int[0],
				new int[0]);

			internal readonly string FullPinyin;
			internal readonly string LegacyPinyin;
			internal readonly string Initials;
			internal readonly int[] FullSourceIndices;
			internal readonly int[] InitialSourceIndices;

			internal PinyinIndex(string fullPinyin, string initials, int[] fullSourceIndices, int[] initialSourceIndices, string legacyPinyin = null)
			{
				FullPinyin = fullPinyin ?? string.Empty;
				LegacyPinyin = legacyPinyin;
				Initials = initials ?? string.Empty;
				FullSourceIndices = fullSourceIndices ?? new int[0];
				InitialSourceIndices = initialSourceIndices ?? new int[0];
			}
		}
	}
}
