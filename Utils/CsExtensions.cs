using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;

namespace io.github.toyota32k.BooLib.Utils;

public static class UtExtensions {
    public static T? GetValue<T>(this WeakReference<T> w) where T : class {
        if (!w.TryGetTarget(out var target)) {
            return null;
        }
        return target;
    }

    //public static V? GetValue<K, V>(this IDictionary<K, V> dic, K key, V? def=default(V)) {
    //    if (!dic.TryGetValue(key, out var value)) {
    //        return def;
    //    }
    //    return value;
    //}
    public static V GetValue<K, V>(this IDictionary<K, V> dic, K key, V def) { 
        if (!dic.TryGetValue(key, out var value)) {
            return def;
        }
        return value;
    }
    public static V? GetValue<K, V>(this IDictionary<K, V> dic, K key) where V : class {
        if (!dic.TryGetValue(key, out var value)) {
            return null;
        }
        return value;
    }

    public static string GetString(this IDictionary<string, object> dic, string key, string defValue="") {
        if (dic.TryGetValue(key, out var value)) {
            return value?.ToString() ?? defValue;
        }
        return defValue;
    }
    [Obsolete("Use GetStringOrNull() instead.")]
    public static string? GetNullableString(this IDictionary<string, object> dic, string key, string? defValue=null) {
        return GetStringOrNull(dic, key, defValue);
    }
    public static string? GetStringOrNull(this IDictionary<string, object> dic, string key, string? defValue = null) {
        if (dic.TryGetValue(key, out var value)) {
            return value?.ToString();
        }
        return defValue;
    }
    public static long GetLong(this IDictionary<string, object> dic, string key, long defValue=0L) {
        if (dic.TryGetValue(key, out var value)) {
            if (value is long l) {
                return l;
            }
            if (value is int i) {
                return i;
            }
            if (value is string s) {
                if (long.TryParse(s, out var l2)) {
                    return l2;
                }
            }
        }
        return defValue;
    }
    public static long GetLong(this IDictionary<string, string> dic, string key, long defValue = 0L) {
        if (dic.TryGetValue(key, out var value)) {
            if (value is string s) {
                if (long.TryParse(s, out var l2)) {
                    return l2;
                }
            }
        }
        return defValue;
    }
    public static int GetInt(this IDictionary<string, object> dic, string key, int defValue=0) {
        return (int)GetLong(dic, key, defValue);
    }

    public static bool IsEmpty<T>(this IEnumerable<T>? v) {
        if (v != null) {
            return !v.Any();
        }
        return true;
    }

    public static bool IsNullOrEmpty<T>(IEnumerable<T> v) {
        return !(v?.Any() ?? false);
    }

    public static IEnumerable<T> ToEnumerable<T>(this IList list) {
        foreach (object item in list) {
            yield return (T)item;
        }
    }

    public static IEnumerable<T> ToSingleEnumerable<T>(this T item) {
        yield return item;
    }

    public static int IndexOfEx<T>(this IList<T> list, Func<T,bool> predicate) {
        return list
            .Index()
            .Where(it => predicate(it.Item))
            .Select(it => it.Index)
            .DefaultIfEmpty(-1)
            .First();
    }

    public static T[] ArrayOf<T>(params T[] args) {
        return args;
    }

    public static bool IsEmpty([NotNullWhen(false)] this string? s) {
        return string.IsNullOrEmpty(s);
    }
    public static bool IsNotEmpty([NotNullWhen(true)] this string? s) {
        return !string.IsNullOrEmpty(s);
    }

    public static bool ContainsIgnoreCase(this string s, string partialText) {
        return s.IndexOf(partialText, StringComparison.CurrentCultureIgnoreCase) >= 0;
    }

    public static T ParseToEnum<T>(string name, T defValue, bool igonreCase = true) where T : struct {
        if (Enum.TryParse<T>(name, igonreCase, out var result)) {
            return result;
        }

        return defValue;
    }

    public static T Also<T>(this T obj, Action<T> fn) {
        fn(obj);
        return obj;
    }
    public static R Let<T,R>(this T obj, Func<T,R> fn) {
        return fn(obj);
    }

    public static T Apply<T>(this T obj, Action<T> fn) where T : class {
        fn(obj);
        return obj;
    }

    public static R Run<T, R>(this T obj, Func<T, R> fn) where T : class {
        return fn(obj);
    }

}
