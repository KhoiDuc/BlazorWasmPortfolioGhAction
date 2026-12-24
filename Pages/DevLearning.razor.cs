using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using BlazorWasmPortfolioGhAction.Components;
using BlazorWasmPortfolioGhAction.Services.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages;

public partial class DevLearning
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private enum ViewMode { Catalog, Feed, Reader }

    [Parameter] public string? SeriesId { get; set; }
    [Parameter] public string? ArticleId { get; set; }

    private DevBlogData? _data;
    private bool _isLoading = true;
    private DevSeries? _selectedSeries;
    private DevArticle? _activeArticle;
    private ViewMode _viewMode = ViewMode.Catalog;
    private int? _selectedLevelFilter = null;
    private string _searchTerm = "";
    private bool _showOnlyBookmarks = false;
    private string? _copiedCodeId = null;
    private readonly Dictionary<string, DevSeries> _loadedSeries = new(StringComparer.OrdinalIgnoreCase);

    private string _catalogSearch = "";
    private string _selectedCatalogCategory = "all";
    private string? _copiedCatalogSeriesId = null;

    private string? _lastAppliedSeriesId;
    private string? _lastAppliedArticleId;
    private bool _copiedShareUrl = false;
    private bool _copiedSeriesUrl = false;
    private string? _copiedArticleCardId = null;

    private HashSet<string> _bookmarkedIds = new();
    private HashSet<string> _readArticleIds = new();
    private bool _showReadOnlyFilter = false;

    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private string GetDevLearningHomeUrl() =>
        CulturePath.Combine(CultureService.UrlLang, "learning/dev-learning");

    private string GetSeriesUrl(string seriesId) =>
        CulturePath.Combine(CultureService.UrlLang, $"learning/dev-learning/{seriesId}");

    private string GetArticleUrl(string seriesId, string articleId) =>
        CulturePath.Combine(CultureService.UrlLang, $"learning/dev-learning/{seriesId}/{articleId}");

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _data = await Http.GetFromJsonAsync<DevBlogData>($"sample-data/dev-learning-index.json?v={DateTime.UtcNow.Ticks}", _jsonOpts);
            await ApplyRouteParametersAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading dev-learning-index.json: {ex.Message}");
        }
        finally
        {
            _isLoading = false;
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (_data != null)
        {
            await ApplyRouteParametersAsync();
        }
    }

    private async Task<DevSeries?> LoadSeriesAsync(string seriesId)
    {
        if (_loadedSeries.TryGetValue(seriesId, out var cached))
            return cached;
        try
        {
            var full = await Http.GetFromJsonAsync<DevSeries>($"sample-data/dev-learning/{seriesId}.json?v={DateTime.UtcNow.Ticks}", _jsonOpts);
            if (full != null)
                _loadedSeries[seriesId] = full;
            return full;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading series {seriesId}: {ex.Message}");
            return null;
        }
    }

    private async Task ApplyRouteParametersAsync()
    {
        if (_data == null || _data.SeriesList == null || _data.SeriesList.Count == 0) return;

        if (string.Equals(SeriesId, _lastAppliedSeriesId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(ArticleId, _lastAppliedArticleId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _lastAppliedSeriesId = SeriesId;
        _lastAppliedArticleId = ArticleId;

        if (!string.IsNullOrEmpty(ArticleId))
        {
            // Find article metadata in index
            var matchedArticle = _data.SeriesList
                .SelectMany(s => s.Articles)
                .FirstOrDefault(a => string.Equals(a.Id, ArticleId, StringComparison.OrdinalIgnoreCase));

            if (matchedArticle != null)
            {
                // Lazy load full series to get article sections/content
                var fullSeries = await LoadSeriesAsync(matchedArticle.SeriesId);
                if (fullSeries != null)
                {
                    var fullArticle = fullSeries.Articles.FirstOrDefault(a => string.Equals(a.Id, ArticleId, StringComparison.OrdinalIgnoreCase));
                    _activeArticle = fullArticle ?? matchedArticle;
                    _selectedSeries = fullSeries;
                }
                else
                {
                    _activeArticle = matchedArticle;
                    _selectedSeries = _data.SeriesList.FirstOrDefault(s => s.Id == matchedArticle.SeriesId) ?? _selectedSeries;
                }
                _viewMode = ViewMode.Reader;
                try
                {
                    _ = JS.InvokeVoidAsync("window.scrollTo", new { top = 180, behavior = "smooth" });
                }
                catch { }
                return;
            }
        }

        if (!string.IsNullOrEmpty(SeriesId))
        {
            var matchedSeries = _data.SeriesList
                .FirstOrDefault(s => string.Equals(s.Id, SeriesId, StringComparison.OrdinalIgnoreCase));

            if (matchedSeries != null)
            {
                // Lazy load full series for article list with sections
                var fullSeries = await LoadSeriesAsync(matchedSeries.Id);
                _selectedSeries = fullSeries ?? matchedSeries;
                _activeArticle = null;
                _viewMode = ViewMode.Feed;
                return;
            }
        }

        _selectedSeries = null;
        _activeArticle = null;
        _viewMode = ViewMode.Catalog;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                var readJson = await JS.InvokeAsync<string?>("localStorage.getItem", "dev_blog_read");
                if (!string.IsNullOrEmpty(readJson))
                {
                    var readList = JsonSerializer.Deserialize<List<string>>(readJson);
                    if (readList != null) _readArticleIds = new HashSet<string>(readList);
                }
            }
            catch { }

            try
            {
                var stored = await JS.InvokeAsync<string?>("localStorage.getItem", "dev_blog_bookmarks");
                if (!string.IsNullOrEmpty(stored))
                {
                    var list = JsonSerializer.Deserialize<List<string>>(stored);
                    if (list != null)
                    {
                        _bookmarkedIds = new HashSet<string>(list);
                    }
                }
                StateHasChanged();
            }
            catch { }
        }

        if (_viewMode == ViewMode.Reader)
        {
            try
            {
                await JS.InvokeVoidAsync("hljs.highlightAll");
            }
            catch { }

            if (_activeArticle != null)
            {
                await MarkArticleReadAsync(_activeArticle.Id);
            }
        }
    }

    private int TotalArticlesCount => _data?.SeriesList?.Sum(s => s.Articles.Count) ?? 0;

    private int CountArticlesByLevel(int levelOrder)
    {
        if (_showOnlyBookmarks)
        {
            return _data?.SeriesList.SelectMany(s => s.Articles).Count(a => _bookmarkedIds.Contains(a.Id) && LevelOrder(a) == levelOrder) ?? 0;
        }
        if (_selectedSeries == null) return 0;
        return _selectedSeries.Articles.Count(a => LevelOrder(a) == levelOrder);
    }

    private DevSeries? GetParentSeries(string seriesId) =>
        _data?.SeriesList.FirstOrDefault(s => string.Equals(s.Id, seriesId, StringComparison.OrdinalIgnoreCase));

    private string GetSeriesCategory(string seriesId)
    {
        var matched = _data?.SeriesList?.FirstOrDefault(s => string.Equals(s.Id, seriesId, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(matched?.Category))
        {
            return matched.Category.Trim().ToLowerInvariant();
        }

        return seriesId switch
        {
            "docker-series" or "k8s-series" or "logging-observability-series" or "load-balancing-series" or "container-vs-vm-series" or "cicd-masterclass-series" or "ssh-masterclass-series" or "dotnet-microservices-docker-k8s-ecosystem-series" => "devops",
            "dotnet-series" or "idempotency-key-series" or "jwt-deep-dive-series" or "db-interview-low-series" or "db-interview-mid-series" or "db-interview-high-series" or "enterprise-auth-series" or "sql-server-tuning-series" or "large-scale-data-processing-series" or "architecture-evolution-series" or "polyglot-persistence-database-series" or "database-api-pagination-series" or "system-design-caching-masterclass-series" or "dotnet-api-documentation-and-testing-series" or "dotnet-auth-monolith-to-microservices-series" or "backend-interview-series" or "kontent-ai-masterclass-series" => "backend",
            "aws-series" or "cloudflare-series" or "app-insights-series" or "free-cloud-deploy-db-series" or "vpn-proxy-testing-series" => "cloud",
            "ai-mcp-series" or "vibe-coding-series" or "rag-gemini-series" or "pr-ai-code-review-series" or "ai-engineer-roadmap-masterclass-series" => "ai",
            "wcag-accessibility-series" or "blazor-fullstack-series" or "tech-career-interview-playbook-series" or "awesome-github-learning-series" => "standards",
            _ => "other"
        };
    }

    private static DateTime ParsePublishedDate(string? dateStr)
    {
        if (string.IsNullOrWhiteSpace(dateStr)) return DateTime.MinValue;
        var parts = dateStr.Trim().Split('/');
        if (parts.Length == 3 &&
            int.TryParse(parts[0], out var d) &&
            int.TryParse(parts[1], out var m) &&
            int.TryParse(parts[2], out var y))
        {
            return new DateTime(y, m, d);
        }
        if (DateTime.TryParse(dateStr.Trim(), out var dt))
        {
            return dt;
        }
        return DateTime.MinValue;
    }

    private static DateTime GetSeriesLatestDate(DevSeries s)
    {
        if (s.Articles == null || s.Articles.Count == 0) return DateTime.MinValue;
        return s.Articles.Max(a => ParsePublishedDate(a.PublishedDate));
    }

    private string GetCategoryLabel(string category)
    {
        if (CultureService.IsEnglish)
        {
            return category switch
            {
                "devops" => "DevOps & Containers",
                "backend" => "Backend & Architecture",
                "cloud" => "Cloud & Infrastructure",
                "ai" => "AI & LLM",
                "standards" => "Frontend & Standards",
                _ => "General"
            };
        }
        return category switch
        {
            "devops" => "DevOps & Container",
            "backend" => "Backend & Kiến Trúc",
            "cloud" => "Cloud & Hạ Tầng",
            "ai" => "AI & LLM",
            "standards" => "Frontend & Tiêu Chuẩn",
            _ => "Khác"
        };
    }

    private int GetCategoryCount(string category)
    {
        if (_data?.SeriesList == null) return 0;
        if (category == "all") return _data.SeriesList.Count;
        return _data.SeriesList.Count(s => GetSeriesCategory(s.Id) == category);
    }

    private IEnumerable<DevSeries> FilteredCatalogSeries
    {
        get
        {
            if (_data?.SeriesList == null) return Enumerable.Empty<DevSeries>();
            var list = _data.SeriesList.AsEnumerable();

            if (_selectedCatalogCategory != "all")
            {
                list = list.Where(s => GetSeriesCategory(s.Id) == _selectedCatalogCategory);
            }

            if (!string.IsNullOrWhiteSpace(_catalogSearch))
            {
                var q = _catalogSearch.Trim().ToLowerInvariant();
                list = list.Where(s =>
                    s.Title.ToLowerInvariant().Contains(q) ||
                    s.TitleVi.ToLowerInvariant().Contains(q) ||
                    s.Description.ToLowerInvariant().Contains(q) ||
                    s.DescriptionVi.ToLowerInvariant().Contains(q) ||
                    s.Articles.Any(a => 
                        a.Title.ToLowerInvariant().Contains(q) || 
                        a.TitleVi.ToLowerInvariant().Contains(q) ||
                        a.Tags.Any(t => t.ToLowerInvariant().Contains(q))));
            }

            return list.OrderByDescending(s => GetSeriesLatestDate(s));
        }
    }

    private void ClearCatalogFilters()
    {
        _catalogSearch = "";
        _selectedCatalogCategory = "all";
    }

    private void BackToCatalog()
    {
        _viewMode = ViewMode.Catalog;
        _selectedSeries = null;
        _activeArticle = null;
        _showOnlyBookmarks = false;
        _selectedLevelFilter = null;
        _searchTerm = "";
        Navigation.NavigateTo(GetDevLearningHomeUrl());
    }

    private void OnSeriesDropdownChanged(ChangeEventArgs e)
    {
        var newId = e.Value?.ToString();
        if (!string.IsNullOrEmpty(newId))
        {
            var targetSeries = _data?.SeriesList.FirstOrDefault(s => s.Id == newId);
            if (targetSeries != null)
            {
                SelectSeries(targetSeries);
            }
        }
    }

    private async Task ShareCatalogSeries(DevSeries s)
    {
        try
        {
            var url = Navigation.ToAbsoluteUri(GetSeriesUrl(s.Id)).ToString();
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", url);
            _copiedCatalogSeriesId = s.Id;
            StateHasChanged();
            await Task.Delay(2000);
            _copiedCatalogSeriesId = null;
            StateHasChanged();
        }
        catch { }
    }

    private IEnumerable<DevArticle> FilteredArticles
    {
        get
        {
            IEnumerable<DevArticle> list;
            if (_showOnlyBookmarks)
            {
                list = _data?.SeriesList.SelectMany(s => s.Articles).Where(a => _bookmarkedIds.Contains(a.Id)) ?? Enumerable.Empty<DevArticle>();
            }
            else
            {
                if (_selectedSeries == null) return Enumerable.Empty<DevArticle>();
                list = _selectedSeries.Articles;
            }

            // Filter by level
            if (_selectedLevelFilter.HasValue)
            {
                list = list.Where(a => LevelOrder(a) == _selectedLevelFilter.Value);
            }

            if (_showReadOnlyFilter)
            {
                list = list.Where(a => _readArticleIds.Contains(a.Id));
            }

            // Filter by search term
            if (!string.IsNullOrWhiteSpace(_searchTerm))
            {
                var t = _searchTerm.Trim().ToLowerInvariant();
                list = list.Where(a =>
                    a.LessonNumber.ToLowerInvariant().Contains(t) ||
                    a.Title.ToLowerInvariant().Contains(t) ||
                    a.TitleVi.ToLowerInvariant().Contains(t) ||
                    a.Summary.ToLowerInvariant().Contains(t) ||
                    a.SummaryVi.ToLowerInvariant().Contains(t) ||
                    a.Tags.Any(tag => tag.ToLowerInvariant().Contains(t)));
            }

            // Order by LevelOrder then lesson
            return list.OrderBy(a => LevelOrder(a));
        }
    }

    private DevArticle? PreviousArticle
    {
        get
        {
            if (_selectedSeries == null || _activeArticle == null) return null;
            var list = _selectedSeries.Articles;
            var idx = list.FindIndex(a => a.Id == _activeArticle.Id);
            return idx > 0 ? list[idx - 1] : null;
        }
    }

    private DevArticle? NextArticle
    {
        get
        {
            if (_selectedSeries == null || _activeArticle == null) return null;
            var list = _selectedSeries.Articles;
            var idx = list.FindIndex(a => a.Id == _activeArticle.Id);
            return (idx >= 0 && idx < list.Count - 1) ? list[idx + 1] : null;
        }
    }

    private void SelectSeries(DevSeries series)
    {
        _selectedSeries = series;
        _showOnlyBookmarks = false;
        _selectedLevelFilter = null;
        _searchTerm = "";
        _viewMode = ViewMode.Feed;
        _activeArticle = null;
        Navigation.NavigateTo(GetSeriesUrl(series.Id));
    }

    private void ToggleBookmarkFilter()
    {
        _showOnlyBookmarks = !_showOnlyBookmarks;
        if (_showOnlyBookmarks)
        {
            _viewMode = ViewMode.Feed;
            _activeArticle = null;
        }
        else
        {
            if (_selectedSeries != null)
            {
                _viewMode = ViewMode.Feed;
            }
            else
            {
                _viewMode = ViewMode.Catalog;
            }
        }
    }

    private void ClearFilters()
    {
        _selectedLevelFilter = null;
        _searchTerm = "";
        _showOnlyBookmarks = false;
    }

    private void ReadArticle(DevArticle article)
    {
        _activeArticle = article;
        if (_selectedSeries == null || _selectedSeries.Id != article.SeriesId)
        {
            _selectedSeries = _data?.SeriesList.FirstOrDefault(s => s.Id == article.SeriesId) ?? _selectedSeries;
        }
        _viewMode = ViewMode.Reader;
        Navigation.NavigateTo(GetArticleUrl(article.SeriesId, article.Id));
        try
        {
            _ = JS.InvokeVoidAsync("window.scrollTo", new { top = 180, behavior = "smooth" });
        }
        catch { }
    }

    private void BackToFeed()
    {
        _activeArticle = null;
        if (_selectedSeries != null)
        {
            _viewMode = ViewMode.Feed;
            Navigation.NavigateTo(GetSeriesUrl(_selectedSeries.Id));
        }
        else
        {
            BackToCatalog();
            return;
        }
        try
        {
            _ = JS.InvokeVoidAsync("window.scrollTo", new { top = 180, behavior = "smooth" });
        }
        catch { }
    }

    private async Task ShareCurrentArticle()
    {
        if (_activeArticle == null || _selectedSeries == null) return;
        var rel = GetArticleUrl(_activeArticle.SeriesId, _activeArticle.Id);
        var url = Navigation.ToAbsoluteUri(rel).ToString();
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", url);
            _copiedShareUrl = true;
            StateHasChanged();
            await Task.Delay(2500);
            _copiedShareUrl = false;
            StateHasChanged();
        }
        catch { }
    }

    private async Task ShareCurrentSeries()
    {
        if (_selectedSeries == null) return;
        var rel = GetSeriesUrl(_selectedSeries.Id);
        var url = Navigation.ToAbsoluteUri(rel).ToString();
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", url);
            _copiedSeriesUrl = true;
            StateHasChanged();
            await Task.Delay(2500);
            _copiedSeriesUrl = false;
            StateHasChanged();
        }
        catch { }
    }

    private async Task ShareSpecificArticle(DevArticle article)
    {
        var rel = GetArticleUrl(article.SeriesId, article.Id);
        var url = Navigation.ToAbsoluteUri(rel).ToString();
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", url);
            _copiedArticleCardId = article.Id;
            StateHasChanged();
            await Task.Delay(2500);
            _copiedArticleCardId = null;
            StateHasChanged();
        }
        catch { }
    }

    private async Task MarkArticleReadAsync(string articleId)
    {
        if (!_readArticleIds.Add(articleId)) return;
        try
        {
            await JS.InvokeVoidAsync("localStorage.setItem", "dev_blog_read", JsonSerializer.Serialize(_readArticleIds));
        }
        catch { }
        StateHasChanged();
    }

    private void ToggleReadFilter() => _showReadOnlyFilter = !_showReadOnlyFilter;

    private int ReadCount => _readArticleIds.Count;

    private async Task ToggleBookmark(string articleId)
    {
        if (!_bookmarkedIds.Remove(articleId))
        {
            _bookmarkedIds.Add(articleId);
        }

        try
        {
            var json = JsonSerializer.Serialize(_bookmarkedIds);
            await JS.InvokeVoidAsync("localStorage.setItem", "dev_blog_bookmarks", json);
        }
        catch { }
    }

    private async Task CopyCodeToClipboard(string sectionId, string code)
    {
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", code);
            _copiedCodeId = sectionId;
            StateHasChanged();

            await Task.Delay(2000);
            if (_copiedCodeId == sectionId)
            {
                _copiedCodeId = null;
                StateHasChanged();
            }
        }
        catch { }
    }

    // ponytail: rank comes from the EN label because levelOrder is unreliable (56/265 index rows disagree with the label,
    // 32 use 5-13). Interview tiers (Low/Mid/High/Architecture) are folded into the nearest of the 4 UI tiers.
    private static int GetLevelRank(DevArticle a)
    {
        var l = (a.Level ?? "").Trim().ToLowerInvariant();
        if (l.StartsWith("beg") || l.StartsWith("low")) return 1;
        if (l.Contains("intermediate") || l.Contains("mid")) return 2;
        if (l.Contains("advanced") || l.Contains("architect")) return 3;
        return 4; // Production, High / Senior
    }

    private string LevelLabel(DevArticle a) => CultureService.IsEnglish ? a.Level : a.LevelVi;

    private string GetLevelCssClass(DevArticle a) => "level-" + GetLevelRank(a) switch
    {
        1 => "beginner",
        2 => "intermediate",
        3 => "advanced",
        _ => "production"
    };

    private string GetLevelIcon(DevArticle a) => GetLevelRank(a) switch
    {
        1 => "🌱",
        2 => "⚡",
        3 => "🔥",
        _ => "🚀"
    };

    // Filter + order by the same rank the badge shows.
    private int LevelOrder(DevArticle a)
    {
        var o = a.LevelOrder;
        return o is >= 1 and <= 4 ? o : GetLevelRank(a);
    }

    private string LessonNumber(DevArticle a)
    {
        var n = a.LessonNumber;
        return CultureService.IsEnglish && n.StartsWith("Bài ") && int.TryParse(n.AsSpan(4), out var i)
            ? $"Lesson {i}"
            : n;
    }

    private string ReadingTime(DevArticle a) =>
        CultureService.IsEnglish ? a.ReadingTime.Replace("phút đọc", "min read") : a.ReadingTime;

    private string SeriesBadge(DevSeries? s)
    {
        var b = s?.Badge;
        if (string.IsNullOrWhiteSpace(b)) return T("Series", "Chuyên Đề");
        const string suffix = "Bài Viết"; // "<n> Bài Viết" is the only localized badge shape; the rest are EN captions.
        return b.EndsWith(suffix) && int.TryParse(b.AsSpan(0, b.Length - suffix.Length).Trim(), out var n)
            ? $"{n} {T("Articles", "Bài Viết")}"            : b;
    }

    private string T(string en, string vi) => CultureService.IsEnglish ? en : vi;

    private async Task TriggerSyntaxHighlightAsync()
    {
        await Task.Delay(60);
        try
        {
            await JS.InvokeVoidAsync("hljs.highlightAll");
        }
        catch { }
    }

    private static MarkupString RenderFormattedText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new MarkupString("");

        var lines = raw.Replace("\r\n", "\n").Split('\n');
        var sb = new System.Text.StringBuilder();

        bool inUl = false;
        bool inOl = false;
        bool inQuote = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            // Check blockquote
            if (trimmed.StartsWith("> "))
            {
                if (inUl) { sb.Append("</ul>"); inUl = false; }
                if (inOl) { sb.Append("</ol>"); inOl = false; }
                if (!inQuote) { sb.Append("<blockquote class=\"dev-article-quote\">"); inQuote = true; }
                var qText = trimmed.Substring(2).Trim();
                sb.Append(FormatInline(qText)).Append("<br />");
                continue;
            }
            else if (inQuote)
            {
                sb.Append("</blockquote>");
                inQuote = false;
            }

            // Check bullet list: - or *
            if (trimmed.StartsWith("- ") || trimmed.StartsWith("* "))
            {
                if (inOl) { sb.Append("</ol>"); inOl = false; }
                if (!inUl) { sb.Append("<ul class=\"dev-article-list\">"); inUl = true; }
                var itemText = trimmed.Substring(2).Trim();
                sb.Append("<li class=\"dev-article-list-item\">").Append(FormatInline(itemText)).Append("</li>");
                continue;
            }

            // Check numbered list: 1. , 2. 
            var matchNum = System.Text.RegularExpressions.Regex.Match(trimmed, @"^(\d+)\.\s+(.*)$");
            if (matchNum.Success)
            {
                if (inUl) { sb.Append("</ul>"); inUl = false; }
                if (!inOl) { sb.Append("<ol class=\"dev-article-olist\">"); inOl = true; }
                sb.Append("<li class=\"dev-article-list-item\">").Append(FormatInline(matchNum.Groups[2].Value)).Append("</li>");
                continue;
            }

            // Close any open lists
            if (inUl) { sb.Append("</ul>"); inUl = false; }
            if (inOl) { sb.Append("</ol>"); inOl = false; }

            // Sub-headings: #### or ###
            if (trimmed.StartsWith("#### "))
            {
                sb.Append("<h4 class=\"dev-sub-heading\">").Append(FormatInline(trimmed.Substring(5).Trim())).Append("</h4>");
                continue;
            }
            if (trimmed.StartsWith("### "))
            {
                sb.Append("<h3 class=\"dev-sub-heading\">").Append(FormatInline(trimmed.Substring(4).Trim())).Append("</h3>");
                continue;
            }

            // Regular paragraph line
            if (trimmed.Length > 0)
            {
                sb.Append("<p class=\"dev-section-paragraph\">").Append(FormatInline(trimmed)).Append("</p>");
            }
        }

        if (inUl) sb.Append("</ul>");
        if (inOl) sb.Append("</ol>");
        if (inQuote) sb.Append("</blockquote>");

        return new MarkupString(sb.ToString());
    }

    private static string FormatInline(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        var s = System.Net.WebUtility.HtmlEncode(CleanText(text));

        // Convert inline code `code` (before bold to prevent collision)
        s = System.Text.RegularExpressions.Regex.Replace(s, @"`([^`]+)`", "<code class=\"dev-inline-code\">$1</code>");

        // Convert bold **text**
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\*\*([^*]+)\*\*", "<strong class=\"dev-bold\">$1</strong>");

        // Convert italic *text* (single asterisk)
        s = System.Text.RegularExpressions.Regex.Replace(s, @"(?<!\*)\*([^*]+)\*(?!\*)", "<em>$1</em>");

        // Convert markdown links: [label](url)
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\[([^\]]+)\]\((https?://[^)]+)\)", "<a href=\"$2\" target=\"_blank\" rel=\"noopener noreferrer\" class=\"dev-inline-link\">$1</a>");

        return s;
    }

    private static string CleanText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var res = System.Text.RegularExpressions.Regex.Replace(text, @"\$[^$\w]*?\\*r?ightarrow[^$\w]*?\$|\\+r?ightarrow|[\r\n\t]+ightarrow", "→", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        res = System.Text.RegularExpressions.Regex.Replace(res, @"\$[^$\w]*?\\*l?eftarrow[^$\w]*?\$|\\+l?eftarrow|[\r\n\t]+eftarrow", "←", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        res = System.Text.RegularExpressions.Regex.Replace(res, @"\$[^$\w]*?\\+to[^$\w]*?\$|\\+to", "→", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return res;
    }

    private string LangHref(string path) => CulturePath.Combine(CultureService.UrlLang, path);
}
