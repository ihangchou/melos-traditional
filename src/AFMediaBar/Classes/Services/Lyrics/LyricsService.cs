using System.Diagnostics;
using AFMediaBar.Classes.Abstractions;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Settings;

namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>
/// 并行检索已启用的歌词源，优先采用当前录音的原生歌词。
/// Retrieves enabled lyric sources concurrently and prefers the active recording's native lyrics.
/// </summary>
public sealed class LyricsService
{
    public static readonly TimeSpan DefaultPerSourceBudget = TimeSpan.FromSeconds(3.5);
    public static readonly TimeSpan DefaultTotalBudget = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PreferredHeadStart = TimeSpan.FromMilliseconds(150);

    internal MusicPlayer2LocalLyrics LocalLyrics { get; init; } = new();
    private readonly IReadOnlyList<ILyricsProvider> _providers;
    private readonly TimeSpan _perSourceBudget;
    private readonly TimeSpan _totalBudget;

    internal KugouLyricsProvider? KugouProvider => _providers.OfType<KugouLyricsProvider>().FirstOrDefault();

    public LyricsService(params ILyricsProvider[] providers)
        : this(DefaultPerSourceBudget, DefaultTotalBudget, providers)
    {
    }

    public LyricsService(TimeSpan perSourceBudget, TimeSpan totalBudget, params ILyricsProvider[] providers)
    {
        _providers = providers;
        _perSourceBudget = perSourceBudget > TimeSpan.Zero ? perSourceBudget : DefaultPerSourceBudget;
        _totalBudget = totalBudget > TimeSpan.Zero ? totalBudget : DefaultTotalBudget;
    }

    public Task<LyricsResult?> GetLyricsAsync(LyricsRequest request, CancellationToken cancellationToken) =>
        GetLyricsAsync(request, cancellationToken, onPlayableLyrics: null);

    internal async Task<LyricsResult?> GetLyricsAsync(
        LyricsRequest request, CancellationToken cancellationToken, Action<LyricsResult>? onPlayableLyrics)
    {
        var localized = JapaneseOriginalLyricsPolicy.Localize(request);
        var chinese = ChineseOriginalLyricsPolicy.Localize(localized);
        var search = CantoneseLyricsPolicy.Localize(chinese);
        if (search == localized)
            search = ChineseOriginalLyricsPolicy.PreferExplicitChineseTitle(localized);
        if (search == localized && !localized.RequireJapaneseOriginal && localized.NetEaseSongId is null && localized.QQTrackNumber == 0)
            search = await AppleChineseTitleLookup.FindAsync(localized, cancellationToken).ConfigureAwait(false) ?? localized;
        bool changedSearchNames = search.Title != localized.Title || search.Artist != localized.Artist ||
            search.Album != localized.Album;
        if (changedSearchNames) search = search with { RequireChineseOriginal = true };
        if (changedSearchNames)
            AppLogService.Current?.Info("Lyrics", $"Original catalogue lookup: {request.Title} -> {search.Title}");
        Action<LyricsResult>? safePreview = onPlayableLyrics is null ? null : preview =>
        {
            var document = CantoneseLyricsPolicy.Mark(preview.Document, search);
            LocalizedLyricTypography.Annotate(document);
            onPlayableLyrics(ReferenceEquals(document, preview.Document) ? preview : preview with { Document = document });
        };
        var result = await GetLyricsCoreAsync(search, cancellationToken, safePreview).ConfigureAwait(false);
        if (result is null && changedSearchNames)
            result = await GetLyricsCoreAsync(localized with { RequireChineseOriginal = search.RequireChineseOriginal }, cancellationToken, safePreview).ConfigureAwait(false);
        if (result is null && localized.RequireJapaneseOriginal && localized.Title != request.Title)
            result = await GetLyricsCoreAsync(request with { RequireJapaneseOriginal = true }, cancellationToken, safePreview).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (result is null) return null;
        var marked = CantoneseLyricsPolicy.Mark(result.Document, search);
        if (!ReferenceEquals(marked, result.Document)) result = result with { Document = marked };
        return await LocalLyricRomanization.EnrichAsync(result, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LyricsResult?> GetLyricsCoreAsync(
        LyricsRequest request,
        CancellationToken cancellationToken,
        Action<LyricsResult>? onPlayableLyrics)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var settings = SettingsManager.Current;
        var hasNetEaseId = !string.IsNullOrWhiteSpace(request.NetEaseSongId);
        request = request with
        {
            MatchStrictness = settings.LyricsMatchStrictness,
            FilterInfoLines = settings.LyricsInfoLineFilterEnabled,
            ArtistSeparators = settings.LyricsArtistSeparators.Separators
        };
        // Read the active local recording first, including when all online catalogs are disabled.
        if (MusicPlayer2ClientControls.IsMusicPlayer2Source(request.SourceAppId))
        {
            var local = await LocalLyrics.FindAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (local is not null) return local;
        }

        // The memory reader can identify a recording by NetEase song ID even without an SMTC session.
        var sourceAppId = hasNetEaseId ? "cloudmusic" : request.SourceAppId;
        var available = hasNetEaseId ? _providers : _providers.Where(p => p.SourceName != LyricsSourceCatalog.NetEase).ToArray();
        var active = LyricsSourcePolicy.ResolveActive(available, settings.LyricsSource, sourceAppId, out var preferred);
        var providers = active.Where(provider => provider is not UnisonLyricsProvider).ToArray();
        // Only after the usual enabled sources fail, and never for non-Apple playback.
        var lastResort = NativeMediaTransport.IsAppleMusic(sourceAppId)
            ? active.OfType<UnisonLyricsProvider>().FirstOrDefault() : null;
        if (providers.Length == 0) return await TryUnisonAsync();

        var startedAt = Stopwatch.GetTimestamp();
        var order = providers.Select(provider => provider.SourceName).ToArray();
        var nativeIndex = Array.IndexOf(order, preferred);
        var firstIsQQ = order[0] == LyricsSourceCatalog.QQMusic;
        var checkNativeWords = preferred is LyricsSourceCatalog.QQMusic or LyricsSourceCatalog.NetEase or LyricsSourceCatalog.NetEaseSearch;
        AppLogService.Current?.Info("Lyrics",
            $"取词开始 / retrieving: \"{request.Title}\" — \"{request.Artist}\" sources=[{string.Join(", ", order)}]");

        using var lookup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var pending = new Dictionary<int, Task<LyricsResult?>>();
        var candidates = new List<(int Index, LyricsResult Result)>();
        var queried = new Dictionary<int, Task<LyricsResult?>>();
        LyricsResult? nativeLines = null;
        var previewPublished = false;
        try
        {
            // A fast native/first QQ hit saves the other requests. For a slow preferred endpoint,
            // overlap its remaining wait with fallback searches instead of paying two full budgets.
            var first = Query(0);
            if ((nativeIndex == 0 || firstIsQQ) && !first.IsCompleted && providers.Length > 1)
            {
                var headStart = TimeSpan.FromTicks(Math.Min(PreferredHeadStart.Ticks, _perSourceBudget.Ticks / 4));
                await Task.WhenAny(first, Task.Delay(headStart, lookup.Token));
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (first.IsCompletedSuccessfully && first.Result is { } fast && IsImmediate(0, fast))
                return await Hit(fast);

            pending.Add(0, first);
            for (var i = 1; i < providers.Length; i++)
                pending.Add(i, Query(i));

            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var next = Task.WhenAny(pending.Values);
                if (pending.Count == 1 && candidates.Count > 0 &&
                    providers[pending.Keys.First()] is LrclibLyricsProvider && !next.IsCompleted)
                {
                    // Never make a usable match wait past the normal window for the slow catalog.
                    var wait = _perSourceBudget - Stopwatch.GetElapsedTime(startedAt);
                    if (wait <= TimeSpan.Zero || nativeLines is not null ||
                        candidates.Any(c => c.Result.MatchScore > LrclibLyricsProvider.TimelineScoreCeiling))
                        break;
                    try { await next.WaitAsync(wait, lookup.Token); }
                    catch (TimeoutException) { break; }
                }
                var completed = await next;
                var index = pending.First(pair => ReferenceEquals(pair.Value, completed)).Key;
                pending.Remove(index);
                var result = await completed;
                cancellationToken.ThrowIfCancellationRequested();
                if (result is not null)
                {
                    if (IsImmediate(index, result)) return await Hit(result);
                    candidates.Add((index, result));
                    if (index == nativeIndex && checkNativeWords && result.Document.SyncType == LyricsSyncType.LineSynced &&
                        (!LyricsAdoptionPolicy.NativeRequiresPerfectSearchMatch(preferred) || result.MatchScore == 100))
                    {
                        nativeLines = result;
                        onPlayableLyrics?.Invoke(result);
                        previewPublished = true;
                    }
                }

                // A perfect match cannot be beaten once the native and all higher-priority
                // sources have reported. A native line-only result needs a verified word upgrade.
                var best = candidates.Where(candidate => candidate.Result.MatchScore == 100 && candidate.Result.Document.SyncType != LyricsSyncType.Unsynced &&
                        (nativeLines is null || LyricsAdoptionPolicy.CanUpgradeNativeLines(nativeLines, candidate.Result, request.DurationSeconds)))
                    .OrderBy(candidate => candidate.Index).FirstOrDefault();
                if (best.Result is not null && (!pending.ContainsKey(nativeIndex) ||
                    LyricsAdoptionPolicy.NativeRequiresPerfectSearchMatch(preferred)))
                {
                    if (!pending.Keys.Any(index => index < best.Index))
                        return await Hit(best.Result);
                    // A higher-priority search can still tie this verified recording. Let the
                    // current track show it while that last choice is being resolved.
                    if (!previewPublished)
                    {
                        onPlayableLyrics?.Invoke(best.Result);
                        previewPublished = true;
                    }
                }
            }

            if (nativeLines is not null) return await Hit(nativeLines);
            var synced = candidates.Where(c => c.Result.Document.SyncType != LyricsSyncType.Unsynced).ToArray();
            var eligible = synced.Length == 0 ? candidates.ToArray() : synced;
            if (lastResort is not null && !eligible.Any(candidate => candidate.Result.MatchScore >= 70) &&
                await TryUnisonAsync() is { } fallback) return await Hit(fallback);
            var winner = LyricsAdoptionPolicy.Adopt(
                eligible.Select(candidate => (order[candidate.Index], candidate.Result.MatchScore)).ToArray(),
                preferred, order);
            if (winner is not null)
                return await Hit(eligible.First(candidate => order[candidate.Index] == winner).Result);

            AppLogService.Current?.Info("Lyrics",
                $"全部来源未命中 / no source hit ({Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds:0} ms): " +
                $"\"{request.Title}\" — \"{request.Artist}\" album=\"{request.Album}\" " +
                $"duration={(request.DurationSeconds is { } seconds ? $"{seconds:0.###}s" : "unknown")}");
            return null;
        }
        finally
        {
            lookup.Cancel();
        }

        async Task<LyricsResult?> TryUnisonAsync()
        {
            if (lastResort is null) return null;
            var budget = _totalBudget == DefaultTotalBudget ? TimeSpan.FromSeconds(5) : _perSourceBudget;
            var result = await TryProviderAsync(lastResort, request, budget, cancellationToken).ConfigureAwait(false);
            if (result is not null)
                AppLogService.Current?.Info("Lyrics", $"Unison fallback hit ({result.Document.SyncType}, {result.Document.Lines.Count} lines)");
            return result;
        }

        bool IsImmediate(int index, LyricsResult result)
        {
            if (result.Document.SyncType == LyricsSyncType.Unsynced) return false;
            if (index == nativeIndex)
                return (!LyricsAdoptionPolicy.NativeRequiresPerfectSearchMatch(preferred) || result.MatchScore == 100) &&
                    (!checkNativeWords || result.Document.SyncType != LyricsSyncType.LineSynced);
            return index == 0 && (result.MatchScore == 100 ||
                (firstIsQQ && LyricsAdoptionPolicy.PassesQQMusicGate(result.MatchScore) &&
                    !candidates.Any(candidate => candidate.Result.MatchScore == 100)));
        }

        Task<LyricsResult?> Query(int index)
        {
            if (queried.TryGetValue(index, out var cachedQuery)) return cachedQuery;
            var remaining = _totalBudget - Stopwatch.GetElapsedTime(startedAt);
            // A cold LRCLIB connection can outlast a domestic source. Only use spare total
            // time when the normal search would otherwise return nothing. Respect custom budgets.
            var budget = providers[index] is LrclibLyricsProvider && _perSourceBudget == DefaultPerSourceBudget
                ? remaining : _perSourceBudget;
            return queried[index] = remaining > TimeSpan.Zero
                ? TryProviderAsync(providers[index], request, remaining < budget ? remaining : budget, lookup.Token)
                : Task.FromResult<LyricsResult?>(null);
        }

        async Task<LyricsResult> Hit(LyricsResult result)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppLogService.Current?.Info("Lyrics",
                $"取词命中 / hit: {result.Source} {result.Document.SourceFormat}/{result.Document.SyncType} " +
                $"lines={result.Document.Lines.Count} ({Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds:0} ms) score={result.MatchScore}");
            if (!NativeMediaTransport.IsAppleMusic(request.SourceAppId) ||
                !settings.TraditionalChineseTranslations || !AppleLyricTranslationMerge.NeedsChinese(result.Document))
                return result;
            onPlayableLyrics?.Invoke(result);
            var remaining = _totalBudget - Stopwatch.GetElapsedTime(startedAt);
            if (remaining <= TimeSpan.Zero) return result;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lookup.Token);
            deadline.CancelAfter(remaining < TimeSpan.FromSeconds(4) ? remaining : TimeSpan.FromSeconds(4));
            var alternatives = Enumerable.Range(0, providers.Length)
                .Where(i => order[i] != result.Source && order[i] != LyricsSourceCatalog.Lrclib)
                .Select(Query).ToList();
            var best = result.Document;
            try
            {
                while (alternatives.Count > 0)
                {
                    var task = await Task.WhenAny(alternatives).WaitAsync(deadline.Token).ConfigureAwait(false);
                    alternatives.Remove(task);
                    var other = await task.ConfigureAwait(false);
                    if (other is not null && other.MatchScore >= 70)
                        best = AppleLyricTranslationMerge.AddMissing(best, other.Document);
                    if (!AppleLyricTranslationMerge.NeedsChinese(best)) break;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
            cancellationToken.ThrowIfCancellationRequested();
            AppLogService.Current?.Info("Lyrics", $"Chinese translation lines: {AppleLyricTranslationMerge.CountChinese(best)} for {request.Title}");
            return ReferenceEquals(best, result.Document) ? result : result with { Document = best };
        }
    }

    private static async Task<LyricsResult?> TryProviderAsync(
        ILyricsProvider provider, LyricsRequest request, TimeSpan budget, CancellationToken cancellationToken)
    {
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(budget);
        Task<LyricsResult?>? task = null;
        try
        {
            task = provider.GetLyricsAsync(request, attempt.Token);
            var result = await task.WaitAsync(attempt.Token).ConfigureAwait(false);
            if (result is not null && NativeMediaTransport.IsAppleMusic(request.SourceAppId) &&
                result.Document.SyncType is LyricsSyncType.Unsynced or LyricsSyncType.Unknown)
                return null;
            if (result is not null && (!JapaneseOriginalLyricsPolicy.Accepts(request, result) || !ChineseOriginalLyricsPolicy.Accepts(request, result)))
            {
                AppLogService.Current?.Info("Lyrics", $"Rejected {provider.SourceName} lyrics in the wrong original language for {request.Title}");
                return null;
            }
            return result;
        }
        catch (OperationCanceledException)
        {
            // A library call may ignore the token. Observe a later fault on that abandoned task.
            if (task is not null)
                _ = task.ContinueWith(static abandoned => _ = abandoned.Exception, CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        catch
        {
            return null;
        }
    }
}
