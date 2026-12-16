# Bàn giao công việc — Review & Phát triển BlazorWasmPortfolioGhAction

> **Cập nhật lần cuối:** 2026-12-17 (phiên làm việc review + phát triển tính năng)
> **Nhánh:** `master` (đã fast-forward từ `bc3fa8f` → `da61faff`, tức là **+24 commit** so với lúc bắt đầu)
> **Trạng thái build:** ❌ **FAIL 2 lỗi** — xem mục [Blockers](#-blockers-ưu-tiên-số-1)
> **Trạng thái test:** ✅ **62/62 pass** (trước khi thêm component mới là 54 pass / 7 fail)

---

## 0. Tóm tắt nhanh

| Hạng mục | Trước khi làm | Hiện tại |
| :--- | :--- | :--- |
| `dotnet pull` | trễ 24 commit | ✅ đã cập nhật |
| Build Release | 0 lỗi / 31 warning | ❌ **2 lỗi** (duplicate `JS`) |
| Test suite | 54 pass / **7 fail** | ✅ **62 pass / 0 fail** |
| CI deploy gh-pages | ❌ đỏ từ 07/12/2026 | ⏳ sẽ xanh sau khi sửa 2 lỗi build |
| Bảo mật XSS | lỗ hổng | ✅ đã vá |

---

## 1. ✅ ĐÃ HOÀN THÀNH

### 1.1. Pull code & chẩn đoán ban đầu

- [x] `git fetch --all --prune` + `git pull --ff-only` → `da61faff`
- [x] Build Release, ghi nhận 31 warning (nullable, CS4014, CA1416)
- [x] Chạy test → phát hiện **7 test fail** do dữ liệu `dev-learning.json` đã bị tách thành 42 file
- [x] Rà soát toàn repo: kích thước asset, dependency thừa, pattern bảo mật

### 1.2. Sửa 7 test hỏng — **đã xong, 62/62 pass**

Nguyên nhân: commit `64bac8fd` xoá `wwwroot/sample-data/dev-learning.json`, thay bằng
`dev-learning-index.json` + `dev-learning/{seriesId}.json`. Test cũ vẫn đọc file đã xoá.

Các file đã sửa:

| File | Thay đổi |
| :--- | :--- |
| `tests/BlazorWasmPortfolioGhAction.Tests/DevLearningData.cs` | **MỚI** — helper `LoadIndex()` / `LoadSeries(id)` / `FindDataPath()` |
| `tests/.../DevLearningJsonTest.cs` | Viết lại: đọc index + từng series, thêm test `TestEveryIndexSeriesHasFullSeriesFileWithMatchingArticles` |
| `tests/.../AuthSeriesBuilder.cs` | `TestAuthSeriesExistsAndValid` → `DevLearningData.LoadSeries(...)` |
| `tests/.../MicroservicesSeriesBuilder.cs` | `TestMicroservicesSeriesExistsAndValid` → `DevLearningData.LoadSeries(...)` |
| `tests/.../ApiDocsSeriesBuilder.cs` | `TestApiDocumentationSeriesExistsAndValid` → `DevLearningData.LoadSeries(...)` |

> ⚠️ **Lưu ý:** 3 method `UpdateDevLearningJsonWith*Series()` trong các Builder vẫn còn
> `Path.GetFullPath(".../dev-learning.json")` — **không được gọi bởi test** nên không ảnh hưởng,
> nhưng nếu ai cần regenerate JSON thì phải sửa. Xem mục [Chưa làm](#2--chưa-làm--việc-cần-tiếp-tục).

### 1.3. Vá lỗ hổng bảo mật (XSS + auth)

| File | Thay đổi | Mức độ |
| :--- | :--- | :--- |
| `Pages/Trading/Components/AiMarkdown.razor` | Bọc `Sanitizer.Sanitize(Html)` + `MarkdownPipeline.DisableHtml()` — trước đây render thẳng `MarkupString` từ output Gemini → **stored XSS** | 🔴 Cao |
| `Services/HtmlSanitizerService.cs` | **Viết lại hoàn toàn**: regex → **DOM-based allowlist bằng AngleSharp**. Giữ allowlist tag/attr, drop `script/style/iframe/object/embed/form/svg/math/...`, unwrap tag lạ, chặn `javascript:`/`vbscript:`/`data:`/`blob:` (đã decode entity + strip control chars), ép `rel="noopener noreferrer"` cho `target=_blank` | 🔴 Cao |
| `Services/Auth/CustomAuthStateProvider.cs` | Thêm `IsExpired(token)`: đọc claim `exp` của JWT, token hết hạn/hỏng → xoá khỏi localStorage + trả `Anonymous()` thay vì vẫn cấp role `Admin`/`Broker` | 🟠 Trung bình |

### 1.4. Tính năng mới — TOEIC (đã code, đã build pass)

| File | Nội dung |
| :--- | :--- |
| `Services/Toeic/ToeicScoreCalculator.cs` | **MỚI** — tách logic quy đổi điểm ETS thuần (pure) khỏi UI, dùng chung cho calculator + mock test |
| `Services/Toeic/ToeicMockTestBuilder.cs` | **MỚI** — sinh đề thi thử Reading từ `GrammarTopics.MiniQuiz` (24 câu thật) + câu Word Form sinh từ kho 2.300 từ, có khử trùng lặp prompt |
| `Pages/ToeicTabs/ToeicMockTestTab.razor` | **MỚI** — thi thử có đồng hồ đếm ngược, đánh dấu câu (flag), bảng điều hướng câu, chấm điểm + CEFR, xem lại câu sai, lưu 20 bài gần nhất vào `localStorage` |
| `Pages/ToeicTabs/ToeicProgressTab.razor` | **MỚI** — dashboard tiến độ: từ đã thuộc, thẻ SRS, số đến hạn, mini quiz ngữ pháp, chuỗi ngày học, lịch sử thi thử; **Xuất/Nhập JSON**; nút đồng bộ Broker API |
| `Services/Toeic/ToeicProgressSyncService.cs` | **MỚI** — `POST /api/toeic/progress` (cần broker-api hỗ trợ endpoint này) |
| `wwwroot/js/toeic-progress.js` | **MỚI** — `toeicProgress.download()` + `toeicProgress.markToday()` |
| `Pages/Toeic.razor` | Thêm tab `mock` + tab `progress`, gọi `markToday()` khi vào trang |
| `Pages/ToeicTabs/ToeicFormatTab.razor` | Bỏ 2 hàm `CalculateListeningScore`/`CalculateReadingScore` trùng lặp → dùng `ToeicScoreCalculator` |
| `Pages/ToeicTabs/ToeicSrsTab.razor` | `async void` → `async Task` (Grade/ResetProgress), thêm `markToday()` |
| `Pages/ToeicTabs/ToeicGrammarTab.razor` | Thêm `MarkActivityAsync()` để ghi nhận ngày học |
| `Extensions/TradingServiceExtensions.cs` | Đăng ký `IToeicProgressSyncService` |
| `wwwroot/index.html` | Nạp `js/toeic-progress.js` |

### 1.5. Tính năng mới — Dev Learning (code xong, **markup chưa nối**)

| File | Nội dung |
| :--- | :--- |
| `Services/DevLearning/DevArticleQuizBuilder.cs` | **MỚI** — sinh quiz "đoạn trích này thuộc mục nào?" từ chính `Sections` của bài viết |
| `Components/DevLearning/DevArticleNotes.razor` | **MỚI** — ô ghi chú cá nhân, autosave debounce 600ms → `localStorage["dev_article_notes"]` |
| `Components/DevLearning/DevArticleQuiz.razor` | **MỚI** — hiển thị quiz, lưu đáp án vào `localStorage["dev_quiz_{articleId}"]`, seed theo articleId để đề ổn định |
| `Pages/DevLearning.razor.cs` | Thêm `_readArticleIds`, `_showReadOnlyFilter`, `MarkArticleRead()`, `ToggleReadFilter()`, `ReadCount`, đọc/ghi `localStorage["dev_blog_read"]`, filter "Đã đọc" trong `FilteredArticles` |

---

## 2. ❌ CHƯA LÀM — Việc cần tiếp tục

### 🔴 Blockers (ưu tiên số 1)

- [ ] **BUILD ĐANG FAIL — 2 lỗi CS0102** `The type 'X' already contains a definition for 'JS'`
  - File: `Components/DevLearning/DevArticleNotes.razor` dòng 3 và `Components/DevLearning/DevArticleQuiz.razor` dòng 3
  - Nguyên nhân: vừa có `@inject IJSRuntime JS` ở đầu file, **vừa** có `[Inject] private IJSRuntime JS` trong `@code { }`
  - Cách sửa: xoá dòng `@inject IJSRuntime JS` ở đầu **hoặc** xoá `[Inject]` trong `@code` (giữ 1 cái thôi)
  - Sau khi sửa: `dotnet build BlazorWasmPortfolioGhAction.csproj -c Release` phải về **0 Error**

### 🟠 Tính năng đang dở dang

- [ ] **Nối markup DevLearning.razor** — code-behind đã xong nhưng UI chưa hiển thị. Cần chèn 3 chỗ:
  1. **Trong reader** (`@* Article Navigation Footer *@`, khoảng dòng 334): chèn trước `<footer class="dev-article-footer-nav">`:
     ```razor
     <DevArticleNotes ArticleId="@_activeArticle.Id" />
     <DevArticleQuiz Article="@_activeArticle" />
     ```
  2. **Sidebar lesson item** (`dev-lesson-meta-row`, khoảng dòng 148): thêm dấu ✓ đã đọc:
     ```razor
     @if (_readArticleIds.Contains(art.Id))
     {
         <i class="bi bi-check-circle-fill dev-read-icon ms-auto" title="Đã đọc"></i>
     }
     ```
  3. **Feed toolbar** (sau chip `level-4`, khoảng dòng 496): thêm chip lọc "Đã đọc":
     ```razor
     <button type="button" class="dev-level-chip dev-read-chip @(_showReadOnlyFilter ? "active" : "")"
             @onclick="ToggleReadFilter">
         <span>✅ @(CultureService.IsEnglish ? "Already Read" : "Đã Đọc")</span>
         <span class="dev-level-count">@ReadCount</span>
     </button>
     ```
  > Ghi chú: lần thử tự động trước đó **fail vì anchor string không khớp** (file dùng CRLF + emoji) — nên dùng `edit` thủ công với ngữ cảnh ngắn thay vì replace nguyên khối.

- [ ] **Viết CSS cho các component mới** — hiện **chưa có style nào**, UI sẽ trông "trần":
  - `wwwroot/css/dev-learning.css`: `.dev-notes-box`, `.dev-notes-header`, `.dev-notes-input`, `.dev-notes-status`, `.dev-read-icon`, `.dev-read-chip`
  - `wwwroot/css/dev-learning.css`: `.dev-quiz-box`, `.dev-quiz-header`, `.dev-quiz-score`, `.dev-quiz-question`, `.dev-quiz-prompt`, `.dev-quiz-options`, `.dev-quiz-option` (+ `.correct`, `.wrong`)
  - `wwwroot/css/toeic.css`: `.toeic-mock*` (~20 class: `-intro`, `-settings`, `-bar`, `-timer`, `-body`, `-question-card`, `-option`, `-grid`, `-cell`, `-result`, `-score-card`, `-review-item`…) và `.toeic-progress*` (`-grid`, `-card`, `-bar`, `-actions`, `-message`)
  - **Quan trọng:** dùng CSS variables có sẵn (`--color-bg-surface`, `--color-text-primary`, `--color-border`, `--color-brand-symbol`) để **tự động đúng cả dark mode và light mode**

- [ ] **i18n cho TOEIC/DevLearning mới** — hiện text hardcode tiếng Việt trong component mới.
  - `Resources/SharedResources.resx` (VI) và `SharedResources.en.resx` (EN) **chưa có key** `Toeic_Mock*`, `Toeic_Progress*`, `Dev_Notes*`, `Dev_Quiz*`
  - Baseline hiện tại: **VI = 1309 key, EN = 1270 key** → EN đang thiếu 45 key của Trading (xem mục dưới)

### 🟡 Nợ kỹ thuật đã phát hiện nhưng chưa sửa

- [ ] **EN resx thiếu 45 key** so với VI (toàn bộ nhóm `Trading_BrokerSell*`, `Trading_BrokerRealized*`, `Trading_BrokerPerf*`, `Trading_BrokerQuickSell*`, `Trading_BrokerTag*`, `Trading_BrokerAiQuestion*`, `Tool_turnstile_*`)
- [ ] **EN resx thừa 6 key** không có trong VI: `Common_Loading`, `Common_Saving`, `Common_LoadingAria`, `Common_LoadingData`, `Common_Searching`, `Nav_LoadingPage`
- [ ] **README sai số liệu:** badge ghi "32 Passed" nhưng thực tế **62 test**; config mẫu ghi `Wiki.RepoOwner` trong khi code dùng `Wiki:GitHubOwner`
- [ ] **Workflow CI** chỉ trigger `push: [master]`, không có `pull_request` → push thẳng mới biết đỏ
- [ ] **`async void` còn 6 chỗ** chưa sửa: `Components/Stopwatch/Stopwatch.razor:49`, `Components/TimerControl/TimerControl.razor:50`, `Pages/ToeicTabs/VocabMatchGame.razor:253`, `Pages/BindingEnergyCalculator.razor:277`, `Pages/QRGenerator.razor.cs:106`, `Shared/MainLayout.razor:62`
- [ ] **`MarkArticleRead` vừa thêm cũng là `async void`** — nên đổi thành `_ = MarkArticleReadAsync(...)` trả `Task`
- [ ] **CS4014** tại `Pages/Trading/Components/BrokerPositionEditor.razor.cs:267` (`AddTag` gọi thiếu `await`) → có thể race khi lưu vị thế
- [ ] **31 warning build** chưa dọn: chủ yếu `CS8618` (non-nullable property) ở các `*.razor.cs`, `CS0168` (`ex` không dùng) ở `QRGenerator.razor.cs:119` + `JokeQuotes.razor:138`, `CS0414` ở `DiscordNotifier.razor:137`
- [ ] **`UpdateDevLearningJsonWith*Series()`** trong 3 Builder test vẫn trỏ `dev-learning.json` đã xoá

### 🟢 Tối ưu chưa làm (đã đo, chưa sửa)

- [ ] **Asset tĩnh ~22 MB** — nặng nhất trong repo:
  - `wwwroot/images` = **10.7 MB** (`degree2.png` 3.5 MB, `degree3.png` 2.1 MB, `degree1.png` 1.8 MB, `photo2.jpg` 1.2 MB, `transcript1.png` 1.0 MB) → chuyển WebP + resize
  - `wwwroot/files` = **6.3 MB** (`khoicv.doc.pdf` 3.9 MB) → nén PDF, xoá `khoicv.doc` (235 KB) nếu không dùng
  - `wwwroot/sample-data` = **4.8 MB** (`toeic.json` 1.2 MB load nguyên khối khi vào `/learning/toeic`) → lazy-load theo tab
- [ ] **Dependency thừa:**
  - `AutoMapper` chỉ dùng cho **1 mapping** (`DiagramParametersPanel`) và đang bị `NoWarn NU1903` → bỏ, map tay
  - `Newtonsoft.Json` chỉ dùng 3 file (`WikiBlock.razor`, `contentHolder.cs`, `RandomFactModel.cs`) → chuyển `System.Text.Json`
  - `Meziantou.Framework` (meta-package) kéo nhiều subpackage đã reference lẻ → bỏ meta
  - `Meziantou.GitLabClient` — grep source = **0 chỗ dùng**
- [ ] **Repo `.git` = 1.1 GiB** (lịch sử ảnh/bootstrap cũ) → cân nhắc BFG/fresh repo
- [ ] **PWA/offline**: `index.html` chủ động **unregister service worker** (do bug 99% loader) → sau khi fix cache mới bật lại offline cho TOEIC/Speaking

### 🔵 Tính năng lớn chưa động tới

- [ ] **Trading:** backtest đa chiến lược + thống kê winrate tổng hợp, trade journal, đồng bộ TCBS định kỳ
- [ ] **Wiki CMS:** tìm kiếm full-text trong nội dung, lịch sử phiên bản, preview trước khi lưu. `WikiBlock.RemoveSection()` hiện là **placeholder rỗng**
- [ ] **Command Flashcards:** `_mastered` **không persist** (mất khi F5), chưa có quiz/ghi chú
- [ ] **Test coverage:** chưa có test cho `HtmlSanitizerService`, `CustomAuthStateProvider`, `ToeicMockTestBuilder`, `DevArticleQuizBuilder`

---

## 3. Lệnh kiểm chứng

```powershell
# Build (phải 0 Error sau khi sửa duplicate JS)
dotnet build BlazorWasmPortfolioGhAction.csproj -c Release --nologo

# Test (phải 62/62)
dotnet test tests/BlazorWasmPortfolioGhAction.Tests/BlazorWasmPortfolioGhAction.Tests.csproj -c Release --nologo
```

Kết quả lần chạy cuối:

```
Build : 2 Error (CS0102 duplicate 'JS') / 1 Warning
Test  : Passed! - Failed: 0, Passed: 62, Skipped: 0, Total: 62
```

---

## 4. Danh sách file đã đổi

**Sửa (14):**
`Extensions/TradingServiceExtensions.cs` · `Pages/DevLearning.razor.cs` · `Pages/Toeic.razor` ·
`Pages/ToeicTabs/ToeicFormatTab.razor` · `Pages/ToeicTabs/ToeicGrammarTab.razor` ·
`Pages/ToeicTabs/ToeicSrsTab.razor` · `Pages/Trading/Components/AiMarkdown.razor` ·
`Services/Auth/CustomAuthStateProvider.cs` · `Services/HtmlSanitizerService.cs` · `wwwroot/index.html` ·
`tests/.../ApiDocsSeriesBuilder.cs` · `tests/.../AuthSeriesBuilder.cs` · `tests/.../DevLearningJsonTest.cs` ·
`tests/.../MicroservicesSeriesBuilder.cs`

**Mới (11):**
`Services/Toeic/ToeicScoreCalculator.cs` · `Services/Toeic/ToeicMockTestBuilder.cs` ·
`Services/Toeic/ToeicProgressSyncService.cs` · `Services/DevLearning/DevArticleQuizBuilder.cs` ·
`Pages/ToeicTabs/ToeicMockTestTab.razor` · `Pages/ToeicTabs/ToeicProgressTab.razor` ·
`Components/DevLearning/DevArticleNotes.razor` · `Components/DevLearning/DevArticleQuiz.razor` ·
`tests/.../DevLearningData.cs` · `wwwroot/js/toeic-progress.js`

> ⚠️ **Chưa commit gì cả** — toàn bộ thay đổi đang ở working tree. Chạy `git status` để xem.

---

## 5. Ghi chú cần biết khi quay lại

1. **`POST /api/toeic/progress` chưa tồn tại ở broker-api.** Nút "Đồng bộ lên Broker API" sẽ trả
   message lỗi HTTP 404/405 nhưng **không crash** — đã xử lý graceful. Muốn dùng thật thì phải
   thêm endpoint đó bên repo `KhoiDuc/BROKER-API`.
2. **`toeic.json` không cache-busting** (`Toeic.razor` load không có `?v=`), khác với DevLearning có `?v={ticks}`.
3. **Dữ liệu DevLearning hiện tại:** `dev-learning-index.json` (metadata, 42 series, 364 KB) +
   42 file `wwwroot/sample-data/dev-learning/*.json` (full sections).
4. **Sandbox:** phiên này chạy `danger-full-access`; workspace ACL ban đầu bị lỗi
   `SetNamedSecurityInfoW failed (Win32 5)` nên mọi lệnh `pwsh` cần quyền đầy đủ.
