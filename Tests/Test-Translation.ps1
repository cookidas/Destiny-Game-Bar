#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../DimGameBar'

function Find-RoslynCsc {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products * -find 'MSBuild\**\Roslyn\csc.exe' | Select-Object -First 1
        if ($found -and (Test-Path -LiteralPath $found)) { return $found }
    }
    $msbuild = (Get-Command MSBuild.exe -ErrorAction SilentlyContinue).Source
    if ($msbuild) {
        $candidate = Join-Path (Split-Path $msbuild -Parent) 'Roslyn\csc.exe'
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    throw 'Roslyn csc.exe를 찾을 수 없습니다. Visual Studio 빌드 도구가 필요합니다.'
}

$csc = Find-RoslynCsc
$servicePath = (Resolve-Path (Join-Path $project 'TranslationService.cs')).Path

$harnessSource = @'
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DimGameBar
{
    internal sealed class MockHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder;
        public List<string> RequestedUrls { get; } = new List<string>();

        public MockHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            this.responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrls.Add(request.RequestUri.ToString());
            return responder(request, cancellationToken);
        }
    }

    internal static class TranslationTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        public static int Main()
        {
            try
            {
                RunAllAsync().GetAwaiter().GetResult();
                Console.WriteLine("PASS: TranslationService (glossary, batching, LRU cache, JSON parsing, 429 fast-fail, schema fallback, cancellation)");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL: " + ex.GetType().Name + ": " + ex.Message);
                return 1;
            }
        }

        private static async Task RunAllAsync()
        {
            // 1. Korean glossary pre/post + inline tag preservation (Unicode escapes keep PS 5.1 BOM-independent)
            var pre = TranslationService.ApplyKoPreGlossary("Clear <g0>Vault of Glass</g0> Damage Phase <v1></v1> with Fireteam");
            var expectedPre = "Clear <g0>\uC720\uB9AC \uAE08\uACE0</g0> \uB51C \uD398\uC774\uC988 <v1></v1> with \uD654\uB825\uD300";
            Check(pre == expectedPre, "Pre-glossary mismatch");
            var postInput = "\uB9CC\uB0A8 2 / \uACE0\uBB38\uAD00 / \uD654\uC7AC \uD300 / \uC624\uB77C\uD074 \uC8FC\uBB38";
            var post = TranslationService.ApplyKoPostFixes(postInput);
            var expectedPost = "\uC778\uCE74\uC6B4\uD130 2 / \uACE0\uBB38\uC790 / \uD654\uB825\uD300 / \uC2E0\uD0C1 \uC21C\uC11C";
            Check(post == expectedPost, "Post-fix mismatch");

            // 2. Batch splitting limits (count <= 24, chars <= 3200)
            var many = new List<string>();
            for (var i = 0; i < 50; i++) many.Add("item-" + i);
            var byCount = TranslationService.SplitIntoBatches(many, 3200, 24);
            Check(byCount.Count == 3 && byCount[0].Count == 24 && byCount[1].Count == 24 && byCount[2].Count == 2, "Batch count split failed");

            var large = new List<string> { new string('a', 2000), new string('b', 2000), new string('c', 500) };
            var byChars = TranslationService.SplitIntoBatches(large, 3200, 24);
            Check(byChars.Count == 2 && byChars[0].Count == 1 && byChars[1].Count == 2, "Batch char split failed");

            // 3. Bounded LRU cache eviction
            var lruService = new TranslationService(new HttpClient(new MockHandler((req, ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))), 2);
            lruService.SetCached("ko", "A", "vA");
            lruService.SetCached("ko", "B", "vB");
            Check(lruService.TryGetCached("ko", "A", out var hitA) && hitA == "vA", "Cache hit A failed");
            lruService.SetCached("ko", "C", "vC"); // B should be evicted because A was recently touched
            Check(lruService.CacheCount == 2, "LRU cache exceeded max size");
            Check(lruService.TryGetCached("ko", "A", out _), "Recently used A was evicted");
            Check(!lruService.TryGetCached("ko", "B", out _), "Least recently used B was not evicted");
            Check(lruService.TryGetCached("ko", "C", out _), "Newly inserted C missing");

            // 4. JSON parsing (single, batch, unicode escape, gtx)
            var singleParsed = TranslationService.ParseChromeTranslateResponse("[\"\\uC720\\uB9AC \\uAE08\\uACE0\",\"en\"]", 1);
            Check(singleParsed.Count == 1 && singleParsed[0] == "\uC720\uB9AC \uAE08\uACE0", "Single dict-chrome-ex parse failed");
            var batchParsed = TranslationService.ParseChromeTranslateResponse("[[\"one\",\"en\"],[\"two\",\"en\"]]", 2);
            Check(batchParsed.Count == 2 && batchParsed[0] == "one" && batchParsed[1] == "two", "Batch dict-chrome-ex parse failed");
            var gtxParsed = TranslationService.ParseGtxResponse("[[[\"Hello \",\"Hello \"],[\"World\",\"World\"]],null,\"en\"]");
            Check(gtxParsed == "Hello World", "GTX parse failed");

            // 5. Normal batch + cache hit avoids duplicate HTTP calls + non-ko skips Korean glossary
            var okHandler = new MockHandler((req, ct) =>
            {
                var json = "[[\"The Witness in Japanese\",\"en\"]]";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            });
            var okService = new TranslationService(new HttpClient(okHandler), 100);
            var ja1 = await okService.TranslateBlocksAsync(new[] { "The Witness" }, "ja", CancellationToken.None);
            Check(ja1.Count == 1 && ja1[0] == "The Witness in Japanese", "Non-ko translation failed");
            Check(okHandler.RequestedUrls.Count == 1, "Expected exactly 1 HTTP request");
            var ja2 = await okService.TranslateBlocksAsync(new[] { "The Witness" }, "ja", CancellationToken.None);
            Check(ja2[0] == "The Witness in Japanese" && okHandler.RequestedUrls.Count == 1, "Second call should hit cache with 0 HTTP requests");

            // 6. HTTP 429 must NOT trigger N sequential gtx fallback requests
            var rateLimitHandler = new MockHandler((req, ct) =>
                Task.FromResult(new HttpResponseMessage((HttpStatusCode)429)));
            var rateLimitService = new TranslationService(new HttpClient(rateLimitHandler), 100);
            var got429 = false;
            try
            {
                await rateLimitService.TranslateBlocksAsync(new[] { "Block 1", "Block 2", "Block 3" }, "ko", CancellationToken.None);
            }
            catch (TranslationTransportException ex)
            {
                got429 = ex.StatusCode == 429;
            }
            Check(got429, "HTTP 429 did not throw TranslationTransportException");
            Check(rateLimitHandler.RequestedUrls.Count == 1, "HTTP 429 fanned out into fallback requests: " + rateLimitHandler.RequestedUrls.Count);

            // 7. Schema mismatch on batch POST falls back cleanly to gtx
            var fallbackHandler = new MockHandler((req, ct) =>
            {
                if (req.RequestUri.AbsolutePath.EndsWith("/t"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"unexpected\":true}", Encoding.UTF8, "application/json")
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("[[[\"fallback-ok\",\"ok\"]]]", Encoding.UTF8, "application/json")
                });
            });
            var fallbackService = new TranslationService(new HttpClient(fallbackHandler), 100);
            var fbResult = await fallbackService.TranslateBlocksAsync(new[] { "Alpha", "Beta" }, "ko", CancellationToken.None);
            Check(fbResult.Count == 2 && fbResult[0] == "fallback-ok" && fbResult[1] == "fallback-ok", "Schema fallback failed");
            Check(fallbackHandler.RequestedUrls.Count == 3, "Expected 1 batch POST + 2 gtx GET calls, got " + fallbackHandler.RequestedUrls.Count);

            // 8. CancellationToken cancels immediately without fallback
            var cts = new CancellationTokenSource();
            cts.Cancel();
            var cancelHandler = new MockHandler((req, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            });
            var cancelService = new TranslationService(new HttpClient(cancelHandler), 100);
            var cancelled = false;
            try
            {
                await cancelService.TranslateBlocksAsync(new[] { "One" }, "ko", cts.Token);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            Check(cancelled && cancelHandler.RequestedUrls.Count == 0, "Pre-cancelled token should abort before HTTP request");
        }
    }
}
'@

$temp = Join-Path ([IO.Path]::GetTempPath()) ('DestinyTranslationTest-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp -Force | Out-Null
try {
    $harnessPath = Join-Path $temp 'TranslationTests.cs'
    $exePath = Join-Path $temp 'TranslationTests.exe'
    [IO.File]::WriteAllText($harnessPath, $harnessSource, (New-Object Text.UTF8Encoding($false)))
    & $csc /nologo /langversion:7.3 /target:exe /reference:System.Net.Http.dll "/out:$exePath" $servicePath $harnessPath
    if ($LASTEXITCODE -ne 0) { throw 'Translation test harness compilation failed' }
    & $exePath
    if ($LASTEXITCODE -ne 0) { throw 'Translation test harness execution failed' }
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}
