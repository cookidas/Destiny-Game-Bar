using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DimGameBar
{
    internal sealed class TranslationTransportException : Exception
    {
        public int StatusCode { get; }

        public TranslationTransportException(string message, int statusCode) : base(message)
        {
            StatusCode = statusCode;
        }
    }

    internal sealed class TranslationService
    {
        public const int DefaultMaxCacheEntries = 2000;
        public const int DefaultMaxBatchChars = 3200;
        public const int DefaultMaxBatchCount = 24;

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);
        private static readonly Regex MarkupTagSplitRegex =
            new Regex("(</?[gv]\\d+>)", RegexOptions.Compiled, RegexTimeout);

        // Korean Destiny 2 terminology glossary (applied only when target language is "ko")
        private static readonly (Regex Pattern, string Replacement)[] DestinyKoPreGlossary =
        {
            (CompileIgnoreCase(@"\bSalvation['’]s Edge\b"), "구원의 경계"),
            (CompileIgnoreCase(@"\bThe Desert Perpetual\b"), "영원의 사막"),
            (CompileIgnoreCase(@"\bDesert Perpetual\b"), "영원의 사막"),
            (CompileIgnoreCase(@"\bRoot of Nightmares\b"), "악몽의 뿌리"),
            (CompileIgnoreCase(@"\bCrota['’]s End\b"), "크로타의 최후"),
            (CompileIgnoreCase(@"\bKing['’]s Fall\b"), "왕의 몰락"),
            (CompileIgnoreCase(@"\bVow of the Disciple\b"), "신도의 서약"),
            (CompileIgnoreCase(@"\bVault of Glass\b"), "유리 금고"),
            (CompileIgnoreCase(@"\bDeep Stone Crypt\b"), "딥 스톤 무덤"),
            (CompileIgnoreCase(@"\bGarden of Salvation\b"), "구원의 정원"),
            (CompileIgnoreCase(@"\bLast Wish\b"), "마지막 소원"),
            (CompileIgnoreCase(@"\bVesper['’]s Host\b"), "베스퍼의 주인"),
            (CompileIgnoreCase(@"\bSundered Doctrine\b"), "분열된 교리"),
            (CompileIgnoreCase(@"\bWarlord['’]s Ruin\b"), "전쟁군주의 폐허"),
            (CompileIgnoreCase(@"\bGhosts of the Deep\b"), "심연의 유령"),
            (CompileIgnoreCase(@"\bSpire of the Watcher\b"), "감시자의 첨탑"),
            (CompileIgnoreCase(@"\bGrasp of Avarice\b"), "탐욕의 손아귀"),
            (CompileIgnoreCase(@"\bPit of Heresy\b"), "이단의 구덩이"),
            (CompileIgnoreCase(@"\bShattered Throne\b"), "조각난 왕관"),
            (CompileIgnoreCase(@"\bDamage [Pp]hase\b"), "딜 페이즈"),
            (CompileIgnoreCase(@"\bDPS [Pp]hase\b"), "딜 페이즈"),
            (CompileIgnoreCase(@"\bWipe [Mm]echanic\b"), "전멸 기믹"),
            (CompileIgnoreCase(@"\bAdd [Cc]lear\b"), "잡몹 처리"),
            (CompileIgnoreCase(@"\bAd [Cc]lear\b"), "잡몹 처리"),
            (CompileIgnoreCase(@"\bFireteams?\b"), "화력팀"),
            (CompileIgnoreCase(@"\bTormentors?\b"), "고문자"),
            (CompileIgnoreCase(@"\bSubjugators?\b"), "예속자"),
            (CompileIgnoreCase(@"\bThe Witness\b"), "목격자"),
            (CompileIgnoreCase(@"\bOverload\b"), "과부하"),
            (CompileIgnoreCase(@"\bUnstoppable\b"), "저지 불가"),
            (CompileIgnoreCase(@"\bEnrage\b"), "광폭화"),
            (CompileIgnoreCase(@"\bEncounters?\b"), "인카운터"),
            (CompileIgnoreCase(@"\bTriumphs?\b"), "업적"),
            (CompileIgnoreCase(@"\bCallouts?\b"), "브리핑"),
        };

        private static readonly (Regex Pattern, string Replacement)[] DestinyKoPostFixes =
        {
            (Compile(@"만남\s*(\d+)"), "인카운터 $1"),
            (Compile(@"고문관"), "고문자"),
            (Compile(@"화재\s*팀"), "화력팀"),
            (Compile(@"클리어\s*추가"), "잡몹 처리"),
            (Compile(@"추가\s*클리어"), "잡몹 처리"),
            (Compile(@"오라클\s*주문"), "신탁 순서"),
        };

        private static readonly HttpClient SharedHttpClient = CreateTranslateClient();

        private readonly HttpClient httpClient;
        private readonly int maxCacheEntries;
        private readonly object cacheLock = new object();
        private readonly Dictionary<string, LinkedListNode<CacheEntry>> cacheMap =
            new Dictionary<string, LinkedListNode<CacheEntry>>(StringComparer.Ordinal);
        private readonly LinkedList<CacheEntry> cacheOrder = new LinkedList<CacheEntry>();

        private sealed class CacheEntry
        {
            public string Key;
            public string Value;
        }

        public TranslationService() : this(SharedHttpClient, DefaultMaxCacheEntries)
        {
        }

        internal TranslationService(HttpClient client, int maxCacheEntries = DefaultMaxCacheEntries)
        {
            httpClient = client ?? throw new ArgumentNullException(nameof(client));
            if (maxCacheEntries <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxCacheEntries));
            this.maxCacheEntries = maxCacheEntries;
        }

        public int CacheCount
        {
            get
            {
                lock (cacheLock)
                    return cacheMap.Count;
            }
        }

        private static Regex CompileIgnoreCase(string pattern) =>
            new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout);

        private static Regex Compile(string pattern) =>
            new Regex(pattern, RegexOptions.Compiled, RegexTimeout);

        private static HttpClient CreateTranslateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            return client;
        }

        public bool TryGetCached(string lang, string preparedText, out string translated)
        {
            var key = MakeCacheKey(lang, preparedText);
            lock (cacheLock)
            {
                if (cacheMap.TryGetValue(key, out var node))
                {
                    if (node != cacheOrder.First)
                    {
                        cacheOrder.Remove(node);
                        cacheOrder.AddFirst(node);
                    }
                    translated = node.Value.Value;
                    return true;
                }
            }
            translated = null;
            return false;
        }

        public void SetCached(string lang, string preparedText, string translated)
        {
            var key = MakeCacheKey(lang, preparedText);
            lock (cacheLock)
            {
                if (cacheMap.TryGetValue(key, out var existing))
                {
                    existing.Value.Value = translated;
                    if (existing != cacheOrder.First)
                    {
                        cacheOrder.Remove(existing);
                        cacheOrder.AddFirst(existing);
                    }
                    return;
                }

                var node = new LinkedListNode<CacheEntry>(new CacheEntry { Key = key, Value = translated });
                cacheOrder.AddFirst(node);
                cacheMap[key] = node;

                while (cacheMap.Count > maxCacheEntries && cacheOrder.Last != null)
                {
                    var oldest = cacheOrder.Last;
                    cacheOrder.RemoveLast();
                    cacheMap.Remove(oldest.Value.Key);
                }
            }
        }

        private static string MakeCacheKey(string lang, string preparedText) => lang + "\0" + preparedText;

        public async Task<IReadOnlyList<string>> TranslateBlocksAsync(
            IReadOnlyList<string> sourceBlocks,
            string targetLanguage,
            CancellationToken cancellationToken)
        {
            if (sourceBlocks == null || sourceBlocks.Count == 0)
                return Array.Empty<string>();

            var lang = string.IsNullOrEmpty(targetLanguage) ? "ko" : targetLanguage;
            var useKoGlossary = string.Equals(lang, "ko", StringComparison.OrdinalIgnoreCase);

            var preparedList = new List<string>(sourceBlocks.Count);
            var toTranslate = new List<string>();
            var pendingSet = new HashSet<string>(StringComparer.Ordinal);

            for (var i = 0; i < sourceBlocks.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var orig = sourceBlocks[i] ?? string.Empty;
                var prepared = useKoGlossary ? ApplyKoPreGlossary(orig) : orig;
                preparedList.Add(prepared);

                if (!TryGetCached(lang, prepared, out _) && pendingSet.Add(prepared))
                    toTranslate.Add(prepared);
            }

            if (toTranslate.Count > 0)
            {
                var batches = SplitIntoBatches(toTranslate, DefaultMaxBatchChars, DefaultMaxBatchCount);
                for (var i = 0; i < batches.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await TranslateBatchPostAsync(batches[i], lang, useKoGlossary, cancellationToken).ConfigureAwait(false);
                }
            }

            var output = new List<string>(preparedList.Count);
            for (var i = 0; i < preparedList.Count; i++)
            {
                output.Add(TryGetCached(lang, preparedList[i], out var cached) ? cached : preparedList[i]);
            }
            return output;
        }

        internal static List<List<string>> SplitIntoBatches(
            IReadOnlyList<string> items,
            int maxChars = DefaultMaxBatchChars,
            int maxCount = DefaultMaxBatchCount)
        {
            var batches = new List<List<string>>();
            var batch = new List<string>();
            var charCount = 0;

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i] ?? string.Empty;
                if (batch.Count > 0 && (charCount + item.Length > maxChars || batch.Count >= maxCount))
                {
                    batches.Add(batch);
                    batch = new List<string>();
                    charCount = 0;
                }
                batch.Add(item);
                charCount += item.Length;
            }

            if (batch.Count > 0)
                batches.Add(batch);

            return batches;
        }

        internal static string ApplyKoPreGlossary(string markup)
        {
            if (string.IsNullOrEmpty(markup))
                return markup;

            var parts = MarkupTagSplitRegex.Split(markup);
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 || parts[i][0] == '<')
                    continue;
                var seg = parts[i];
                for (var j = 0; j < DestinyKoPreGlossary.Length; j++)
                    seg = DestinyKoPreGlossary[j].Pattern.Replace(seg, DestinyKoPreGlossary[j].Replacement);
                parts[i] = seg;
            }
            return string.Concat(parts);
        }

        internal static string ApplyKoPostFixes(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            var result = text;
            for (var i = 0; i < DestinyKoPostFixes.Length; i++)
                result = DestinyKoPostFixes[i].Pattern.Replace(result, DestinyKoPostFixes[i].Replacement);
            return result;
        }

        private async Task TranslateBatchPostAsync(
            List<string> batch,
            string lang,
            bool useKoGlossary,
            CancellationToken cancellationToken)
        {
            try
            {
                var results = await CallChromeTranslatePostAsync(batch, lang, cancellationToken).ConfigureAwait(false);
                if (results.Count == batch.Count)
                {
                    for (var i = 0; i < batch.Count; i++)
                    {
                        var final = useKoGlossary ? ApplyKoPostFixes(results[i]) : results[i];
                        SetCached(lang, batch[i], final);
                    }
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (TranslationTransportException)
            {
                // Do not fan out into N sequential fallback requests on rate-limit (429) or server/network outage.
                throw;
            }
            catch (HttpRequestException)
            {
                throw;
            }
            catch (FormatException)
            {
                // Batch JSON schema changed or returned unexpected shape; fall back to gtx per item below.
            }

            for (var i = 0; i < batch.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var translated = await CallGtxSingleAsync(batch[i], lang, cancellationToken).ConfigureAwait(false);
                var final = useKoGlossary ? ApplyKoPostFixes(translated) : translated;
                SetCached(lang, batch[i], final);
            }
        }

        private async Task<List<string>> CallChromeTranslatePostAsync(
            List<string> batch,
            string lang,
            CancellationToken cancellationToken)
        {
            var url = "https://translate.googleapis.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl=" +
                      Uri.EscapeDataString(lang);
            var form = new StringBuilder();
            for (var i = 0; i < batch.Count; i++)
            {
                if (i > 0) form.Append('&');
                form.Append("q=").Append(Uri.EscapeDataString(batch[i]));
            }

            using (var request = new HttpRequestMessage(HttpMethod.Post, url))
            using (var content = new StringContent(form.ToString(), Encoding.UTF8, "application/x-www-form-urlencoded"))
            {
                request.Content = content;
                using (var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    EnsureSuccessOrClassify(response);
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return ParseChromeTranslateResponse(body, batch.Count);
                }
            }
        }

        private async Task<string> CallGtxSingleAsync(string text, string lang, CancellationToken cancellationToken)
        {
            var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
                      Uri.EscapeDataString(lang) + "&dt=t&q=" + Uri.EscapeDataString(text);
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            using (var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
            {
                EnsureSuccessOrClassify(response);
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return ParseGtxResponse(body);
            }
        }

        private static void EnsureSuccessOrClassify(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
                return;

            var code = (int)response.StatusCode;
            if (code == 429)
                throw new TranslationTransportException("번역 요청 한도를 초과했습니다 (HTTP 429). 잠시 후 다시 시도해 주세요.", code);
            if (code >= 500)
                throw new TranslationTransportException($"번역 서버가 일시적으로 응답하지 않습니다 (HTTP {code}).", code);
            throw new TranslationTransportException($"번역 요청이 거부되었습니다 (HTTP {code}).", code);
        }

        internal static List<string> ParseChromeTranslateResponse(string body, int expectedCount)
        {
            var parsed = SimpleJson.Parse(body) as List<object>;
            if (parsed == null)
                throw new FormatException("Expected JSON array from dict-chrome-ex endpoint.");

            var results = new List<string>(expectedCount);
            if (expectedCount == 1 && parsed.Count == 2 &&
                parsed[0] is string singleTranslated && parsed[1] is string)
            {
                results.Add(singleTranslated);
                return results;
            }

            for (var i = 0; i < parsed.Count; i++)
            {
                if (parsed[i] is List<object> pair)
                {
                    results.Add(pair.Count > 0 && pair[0] is string s ? s : string.Empty);
                }
                else if (parsed[i] is string s)
                {
                    results.Add(s);
                }
            }

            return results;
        }

        internal static string ParseGtxResponse(string body)
        {
            var root = SimpleJson.Parse(body) as List<object>;
            if (root == null || root.Count == 0 || !(root[0] is List<object> segments))
                throw new FormatException("Expected nested JSON array from gtx endpoint.");

            var sb = new StringBuilder();
            for (var i = 0; i < segments.Count; i++)
            {
                if (segments[i] is List<object> seg && seg.Count > 0 && seg[0] is string part)
                    sb.Append(part);
            }
            return sb.ToString();
        }

        // Minimal RFC 8259 JSON parser with zero WinRT dependencies so TranslationService can be unit-tested cleanly.
        private sealed class SimpleJson
        {
            private readonly string text;
            private int pos;

            private SimpleJson(string text)
            {
                this.text = text ?? string.Empty;
            }

            public static object Parse(string json)
            {
                if (string.IsNullOrWhiteSpace(json))
                    throw new FormatException("Empty JSON payload.");
                var parser = new SimpleJson(json);
                var value = parser.ReadValue();
                parser.SkipWhitespace();
                if (parser.pos != parser.text.Length)
                    throw new FormatException("Unexpected trailing characters in JSON.");
                return value;
            }

            private void SkipWhitespace()
            {
                while (pos < text.Length && char.IsWhiteSpace(text[pos]))
                    pos++;
            }

            private object ReadValue()
            {
                SkipWhitespace();
                if (pos >= text.Length)
                    throw new FormatException("Unexpected end of JSON.");

                var ch = text[pos];
                if (ch == '"') return ReadString();
                if (ch == '[') return ReadArray();
                if (ch == '{') return ReadObject();
                if (ch == 't') { ExpectLiteral("true"); return true; }
                if (ch == 'f') { ExpectLiteral("false"); return false; }
                if (ch == 'n') { ExpectLiteral("null"); return null; }
                if (ch == '-' || (ch >= '0' && ch <= '9')) return ReadNumber();

                throw new FormatException("Unexpected JSON token at position " + pos);
            }

            private List<object> ReadArray()
            {
                pos++; // '['
                var list = new List<object>();
                SkipWhitespace();
                if (pos < text.Length && text[pos] == ']')
                {
                    pos++;
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue());
                    SkipWhitespace();
                    if (pos >= text.Length)
                        throw new FormatException("Unterminated JSON array.");
                    if (text[pos] == ']')
                    {
                        pos++;
                        return list;
                    }
                    if (text[pos] != ',')
                        throw new FormatException("Expected ',' in JSON array.");
                    pos++;
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                pos++; // '{'
                var map = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();
                if (pos < text.Length && text[pos] == '}')
                {
                    pos++;
                    return map;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (pos >= text.Length || text[pos] != '"')
                        throw new FormatException("Expected string key in JSON object.");
                    var key = ReadString();
                    SkipWhitespace();
                    if (pos >= text.Length || text[pos] != ':')
                        throw new FormatException("Expected ':' in JSON object.");
                    pos++;
                    map[key] = ReadValue();
                    SkipWhitespace();
                    if (pos >= text.Length)
                        throw new FormatException("Unterminated JSON object.");
                    if (text[pos] == '}')
                    {
                        pos++;
                        return map;
                    }
                    if (text[pos] != ',')
                        throw new FormatException("Expected ',' in JSON object.");
                    pos++;
                }
            }

            private string ReadString()
            {
                pos++; // '"'
                var sb = new StringBuilder();
                while (pos < text.Length)
                {
                    var ch = text[pos++];
                    if (ch == '"')
                        return sb.ToString();
                    if (ch != '\\')
                    {
                        sb.Append(ch);
                        continue;
                    }

                    if (pos >= text.Length)
                        throw new FormatException("Unterminated escape sequence.");
                    var esc = text[pos++];
                    switch (esc)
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
                            if (pos + 4 > text.Length)
                                throw new FormatException("Invalid unicode escape.");
                            var hex = text.Substring(pos, 4);
                            pos += 4;
                            sb.Append((char)ushort.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            break;
                        default:
                            throw new FormatException("Unknown escape sequence '\\" + esc + "'.");
                    }
                }
                throw new FormatException("Unterminated JSON string.");
            }

            private double ReadNumber()
            {
                var start = pos;
                if (text[pos] == '-') pos++;
                while (pos < text.Length && char.IsDigit(text[pos])) pos++;
                if (pos < text.Length && text[pos] == '.')
                {
                    pos++;
                    while (pos < text.Length && char.IsDigit(text[pos])) pos++;
                }
                if (pos < text.Length && (text[pos] == 'e' || text[pos] == 'E'))
                {
                    pos++;
                    if (pos < text.Length && (text[pos] == '+' || text[pos] == '-')) pos++;
                    while (pos < text.Length && char.IsDigit(text[pos])) pos++;
                }
                var slice = text.Substring(start, pos - start);
                return double.Parse(slice, CultureInfo.InvariantCulture);
            }

            private void ExpectLiteral(string literal)
            {
                if (pos + literal.Length > text.Length ||
                    string.CompareOrdinal(text, pos, literal, 0, literal.Length) != 0)
                    throw new FormatException("Expected literal '" + literal + "'.");
                pos += literal.Length;
            }
        }
    }
}
