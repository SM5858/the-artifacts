using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TheArtifacts.Core.Guardian;

namespace TheArtifacts.LocalServer
{
    /// <summary>
    /// Reads and writes the JSON the local stand-in server (tools/LiveEval serve) exchanges. Engine-free on purpose:
    /// <see cref="GuardianDecision"/> has auto-properties, which JsonUtility cannot fill, and the project has no
    /// Newtonsoft package. The server's tests compile this file too, so both ends are checked against each other.
    /// Property names are matched case-insensitively (the server writes PascalCase, like Cloud Code).
    /// </summary>
    public static class GuardianDecisionJson
    {
        /// <summary>The request body: <c>{equippedArtifactIds, attemptsOnThisGuardian, adaptive, guardianId}</c>, and <c>skillIds</c> and <c>passiveSkill</c> when the call has them.</summary>
        public static string WriteCall(GuardianCall call)
        {
            var sb = new StringBuilder();
            sb.Append("{\"equippedArtifactIds\":[");
            for (var i = 0; i < call.EquippedArtifactIds.Length; i++)
            {
                if (i > 0) sb.Append(',');
                WriteString(sb, call.EquippedArtifactIds[i]);
            }
            sb.Append("],\"attemptsOnThisGuardian\":").Append(call.AttemptsOnThisGuardian.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"adaptive\":").Append(call.Adaptive ? "true" : "false");
            sb.Append(",\"guardianId\":");
            WriteString(sb, call.GuardianId);
            if (call.SkillIds != null)
            {
                sb.Append(",\"skillIds\":[");
                for (var i = 0; i < call.SkillIds.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteString(sb, call.SkillIds[i]);
                }
                sb.Append(']');
            }
            if (!string.IsNullOrEmpty(call.PassiveSkill))
            {
                sb.Append(",\"passiveSkill\":");
                WriteString(sb, call.PassiveSkill);
            }
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>Parses a decision; throws <see cref="FormatException"/> if the text is not a JSON object.</summary>
        public static GuardianDecision ReadDecision(string json)
        {
            var parser = new Parser(json ?? "");
            var root = parser.ParseDocument() as Dictionary<string, object>
                       ?? throw new FormatException("The Guardian server did not return a JSON object.");

            var d = new GuardianDecision
            {
                StatTier = Str(root, "StatTier"),
                SkillIds = StrArray(root, "SkillIds"),
                StrategyId = Str(root, "StrategyId"),
                Adaptive = Bool(root, "Adaptive"),
                UsedFallback = Bool(root, "UsedFallback"),
                FallbackReason = Str(root, "FallbackReason"),
                ProposedSetup = Str(root, "ProposedSetup"),
                SnapshotHash = Str(root, "SnapshotHash"),
                GearScore = (int)Num(root, "GearScore"),
                AttemptsOnThisGuardian = (int)Num(root, "AttemptsOnThisGuardian"),
                GuardianId = Str(root, "GuardianId"),
                Eased = Bool(root, "Eased"),
                Announcement = Str(root, "Announcement"),
                Model = Str(root, "Model"),
                LatencyMs = (long)Num(root, "LatencyMs"),
                InputTokens = (long)Num(root, "InputTokens"),
                OutputTokens = (long)Num(root, "OutputTokens"),
                StopReason = Str(root, "StopReason"),
            };
            return d;
        }

        static object Get(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v : null;
        static string Str(Dictionary<string, object> o, string key) => Get(o, key) as string;
        static bool Bool(Dictionary<string, object> o, string key) => Get(o, key) is bool b && b;
        static double Num(Dictionary<string, object> o, string key) => Get(o, key) is double n ? n : 0;

        static string[] StrArray(Dictionary<string, object> o, string key)
        {
            if (!(Get(o, key) is List<object> list)) return null;
            var result = new string[list.Count];
            for (var i = 0; i < list.Count; i++) result[i] = list[i] as string;
            return result;
        }

        static void WriteString(StringBuilder sb, string s)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>A small recursive-descent JSON parser: objects (case-insensitive keys), arrays, strings, numbers, literals.</summary>
        sealed class Parser
        {
            const int MaxDepth = 32;
            readonly string _s;
            int _i;

            public Parser(string s) { _s = s; }

            public object ParseDocument()
            {
                var value = ParseValue(0);
                SkipWhitespace();
                if (_i != _s.Length) throw Error("trailing characters");
                return value;
            }

            object ParseValue(int depth)
            {
                if (depth > MaxDepth) throw Error("nesting too deep");
                SkipWhitespace();
                if (_i >= _s.Length) throw Error("unexpected end");
                var c = _s[_i];
                switch (c)
                {
                    case '{': return ParseObject(depth);
                    case '[': return ParseArray(depth);
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw Error("unexpected character");
                }
            }

            Dictionary<string, object> ParseObject(int depth)
            {
                var o = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                _i++;
                SkipWhitespace();
                if (Peek() == '}') { _i++; return o; }
                while (true)
                {
                    SkipWhitespace();
                    if (Peek() != '"') throw Error("expected a property name");
                    var key = ParseString();
                    SkipWhitespace();
                    if (Peek() != ':') throw Error("expected ':'");
                    _i++;
                    o[key] = ParseValue(depth + 1);
                    SkipWhitespace();
                    var c = Peek();
                    _i++;
                    if (c == '}') return o;
                    if (c != ',') throw Error("expected ',' or '}'");
                }
            }

            List<object> ParseArray(int depth)
            {
                var list = new List<object>();
                _i++;
                SkipWhitespace();
                if (Peek() == ']') { _i++; return list; }
                while (true)
                {
                    list.Add(ParseValue(depth + 1));
                    SkipWhitespace();
                    var c = Peek();
                    _i++;
                    if (c == ']') return list;
                    if (c != ',') throw Error("expected ',' or ']'");
                }
            }

            string ParseString()
            {
                _i++;  // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (_i >= _s.Length) throw Error("unterminated string");
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) throw Error("unterminated escape");
                    var e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw Error("bad \\u escape");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Error("bad escape");
                    }
                }
            }

            double ParseNumber()
            {
                var start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                    throw Error("bad number");
                return n;
            }

            void Expect(string literal)
            {
                if (string.CompareOrdinal(_s, _i, literal, 0, literal.Length) != 0) throw Error("bad literal");
                _i += literal.Length;
            }

            char Peek() => _i < _s.Length ? _s[_i] : '\0';

            void SkipWhitespace()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            FormatException Error(string what) => new FormatException($"Invalid JSON from the Guardian server: {what} at {_i}.");
        }
    }
}
