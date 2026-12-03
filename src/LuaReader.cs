// Framesmith by generalwrex. Created 2026-12-02.
// Read the LICENSE file before using any of this code.
// Reads the Lua tables WoW writes (saved data, designs) as plain text: nothing in them runs.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Framesmith
{
    // ------------------------------------------------------------------
    // Saved data: WoW writes "Name = { ["key"] = value, ... }" Lua tables
    // ------------------------------------------------------------------
    public class LuaReader
    {
        readonly string s;
        int p;
        public LuaReader(string text) { s = text; p = 0; }

        public static Dictionary<string, object> ReadFile(string text)
        {
            var r = new LuaReader(text);
            var top = new Dictionary<string, object>();
            while (true)
            {
                r.Skip();
                if (r.p >= r.s.Length) break;
                var m = Regex.Match(r.s.Substring(r.p, Math.Min(200, r.s.Length - r.p)), @"^([A-Za-z_][A-Za-z0-9_]*)\s*=");
                if (!m.Success) throw new FormatException("Expected Name = at " + r.p);
                r.p += m.Length;
                top[m.Groups[1].Value] = r.Value();
            }
            return top;
        }

        void Skip()
        {
            while (p < s.Length)
            {
                char c = s[p];
                if (char.IsWhiteSpace(c)) { p++; continue; }
                if (c == '-' && p + 1 < s.Length && s[p + 1] == '-')
                {
                    int e = s.IndexOf('\n', p);
                    p = e < 0 ? s.Length : e + 1;
                    continue;
                }
                break;
            }
        }

        object Value()
        {
            Skip();
            if (p >= s.Length) throw new FormatException("Unexpected end");
            char c = s[p];
            if (c == '{') return Table();
            if (c == '"' || c == '\'') return Str();
            if (c == '-' || c == '.' || char.IsDigit(c)) return Number();
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("nil")) return null;
            throw new FormatException("Unexpected '" + c + "' at " + p);
        }

        bool Word(string w)
        {
            if (string.CompareOrdinal(s, p, w, 0, w.Length) != 0) return false;
            int e = p + w.Length;
            if (e < s.Length && (char.IsLetterOrDigit(s[e]) || s[e] == '_')) return false;
            p = e;
            return true;
        }

        object Number()
        {
            var m = Regex.Match(s.Substring(p, Math.Min(64, s.Length - p)), @"^-?(0x[0-9a-fA-F]+|\d*\.?\d+([eE][-+]?\d+)?)");
            if (!m.Success) throw new FormatException("Bad number at " + p);
            p += m.Length;
            string t = m.Value;
            if (t.Contains("0x")) return (double)Convert.ToInt64(t.Replace("-", "").Replace("0x", ""), 16) * (t.StartsWith("-") ? -1 : 1);
            return double.Parse(t, CultureInfo.InvariantCulture);
        }

        string Str()
        {
            char q = s[p++];
            var sb = new StringBuilder();
            while (true)
            {
                if (p >= s.Length) throw new FormatException("Unfinished text");
                char c = s[p++];
                if (c == q) break;
                if (c != '\\') { sb.Append(c); continue; }
                char n = s[p++];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'a': sb.Append('\a'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'v': sb.Append('\v'); break;
                    case '\\': sb.Append('\\'); break;
                    case '"': sb.Append('"'); break;
                    case '\'': sb.Append('\''); break;
                    case '\n': sb.Append('\n'); break;
                    case '\r': sb.Append('\n'); if (p < s.Length && s[p] == '\n') p++; break;
                    default:
                        if (char.IsDigit(n))
                        {
                            int start = p - 1, len = 1;
                            while (len < 3 && p < s.Length && char.IsDigit(s[p])) { p++; len++; }
                            sb.Append((char)int.Parse(s.Substring(start, len), CultureInfo.InvariantCulture));
                        }
                        else sb.Append(n);
                        break;
                }
            }
            return sb.ToString();
        }

        Dictionary<object, object> Table()
        {
            p++;
            var t = new Dictionary<object, object>();
            int n = 0;
            while (true)
            {
                Skip();
                if (p >= s.Length) throw new FormatException("Unfinished table");
                if (s[p] == '}') { p++; break; }
                object key = null;
                if (s[p] == '[')
                {
                    p++;
                    key = Value();
                    Skip();
                    if (s[p] != ']') throw new FormatException("Expected ] at " + p);
                    p++;
                    Skip();
                    if (s[p] != '=') throw new FormatException("Expected = at " + p);
                    p++;
                }
                else
                {
                    var m = Regex.Match(s.Substring(p, Math.Min(200, s.Length - p)), @"^([A-Za-z_][A-Za-z0-9_]*)\s*=(?!=)");
                    if (m.Success) { key = m.Groups[1].Value; p += m.Length; }
                }
                var v = Value();
                if (key == null) { n++; key = (double)n; }
                if (v != null) t[key] = v;
                Skip();
                if (p < s.Length && (s[p] == ',' || s[p] == ';')) p++;
            }
            return t;
        }
    }

    public static class Text
    {
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // Files are read as UTF-8 (what the game writes); the Lua reader works on the characters.
        public static string Read(string path) { return File.ReadAllText(path, Utf8); }

        // A Lua string literal (quotes, backslashes, new lines and control characters escaped)
        public static string Quote(string v)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in v)
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 32) sb.Append("\\" + ((int)c).ToString("000"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        public static string Hash(string v)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(Utf8.GetBytes(v))).Replace("-", "");
        }
    }

}
