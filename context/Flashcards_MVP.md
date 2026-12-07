> Cập nhật kiến trúc 2026-12-08: đã gộp JapaneseAIDbContext, JapaneseAI.Tests và chuyển các module sang DB thật. Xem [Architecture_Refactor.md](Architecture_Refactor.md); cấu hình runtime chỉ còn DefaultConnection và TestConnection. Các mục bên dưới ghi lại giai đoạn trước refactor.

> Cập nhật 2026-12-08: Flashcards đã dùng tài khoản Identity, không còn hồ sơ cookie thử nghiệm. Xem [Auth_MVP.md](Auth_MVP.md) để đăng ký, xác nhận email và đăng nhập; các bộ thử nghiệm cũ vẫn được giữ riêng.

# Flashcards MVP — 2026-12-02

## Chức năng

- Sidebar Flashcards: tạo, sửa, xóa bộ thẻ cá nhân; tìm kiếm thẻ; tải thêm 40 thẻ/lần.
- Thẻ tự tạo không cần có từ trong database: mặt trước, mặt sau, cách đọc, ví dụ/ngữ cảnh, ghi chú.
- Thêm từ trang chi tiết Vocabulary, Kanji, Grammar; Grammar hỗ trợ thêm cả câu ví dụ.
- Reading: bôi đen → `Tra từ` hoặc `＋ Flashcard`. Tạo thẻ trực tiếp không gọi AI/từ điển. Giữ câu chứa đoạn chọn làm ngữ cảnh, loại bỏ ruby/furigana khỏi văn bản. Kết quả tra từ có nút thêm thẻ; không tìm thấy vẫn cho tự tạo.
- Popup giữa màn hình chỉnh sửa trước khi lưu; chọn bộ thẻ hoặc tạo bộ mới tại chỗ; tra gợi ý chỉ khi người dùng yêu cầu.
- Chỉnh sửa/chuyển bộ/xóa thẻ; chặn trùng trong cùng bộ, thông báo xung đột khi dữ liệu đã thay đổi.
- Học: lật mặt trước/sau, thẻ trước/tiếp theo, tự tải trang tiếp theo, hoàn thành và học lại. Chưa có SRS/lịch ôn tập, không ghi thống kê tiến độ dài hạn.
- Snapshot riêng: sửa thẻ không thay đổi từ điển/Grammar/Reading gốc. Thẻ vẫn giữ nội dung khi nguồn bị thay đổi.

## Database và hồ sơ

- `ConnectionStrings:FlashcardsConnection` đã cấu hình trong API user-secrets, trỏ `japanese_ai_test_db`.
- Context riêng `FlashcardsDbContext`; bảng `FlashcardDecks`, `Flashcards`; migration history `__FlashcardsMigrationsHistory`.
- Migration `20261202114237_InitialFlashcards` đã áp dụng vào **test DB**. Không chạy migration này bằng JapaneseAIDbContext và không migrate DB chính.
- Chế độ thử nghiệm Development: cookie HttpOnly/SameSite Strict chứa UUID hồ sơ, tất cả API lọc theo OwnerId và yêu cầu `X-Flashcards-Request: 1`. Đây chưa phải tài khoản/authentication thật; API Flashcards trả 404 ngoài Development.
- Dùng cùng trình duyệt và hostname để xem lại bộ thẻ. Xóa cookie sẽ mất liên kết tới hồ sơ cũ; không có đồng bộ thiết bị hoặc phục hồi hồ sơ ở MVP này.
- Khi có auth thật, thay bộ giải quyết owner bằng user ID đã xác thực; thiết kế migration gắn hồ sơ thử nghiệm vào tài khoản trước khi phát hành.
- Không gọi AI; không sửa hoặc restart worker đang chạy. Không commit/push/autoapprove.

## Cách thử trên web

1. Khởi động lại **API đang debug** để nhận code mới, chỉ chạy một API trên port 7161. Giữ nguyên các worker khác. Frontend chạy `npm run dev` tại `japaneseai-web` như trước.
2. Reload trình duyệt, mở sidebar **Flashcards** → **Tạo bộ thẻ**.
3. Mở bộ → **Tạo thẻ riêng**, nhập từ bất kỳ và nghĩa tự viết → **Lưu thẻ**. Thử **Sửa thẻ**, chọn bộ khác để chuyển.
4. Tại Vocabulary/Kanji/Grammar, nhấn **＋ Flashcard**, chỉnh nội dung và lưu.
5. Mở bài Reading, bôi đen từ → **＋ Flashcard**; tự nhập nghĩa và lưu. Có thể chọn **Tra từ** trước để dùng gợi ý.
6. Mở bộ → **Học bộ thẻ** → lật → tiếp theo → hoàn thành. Thử refresh để xác nhận nội dung đã lưu.

## File và kiểm thử

- API: `JapaneseAI.Api/Controllers/FlashcardsController.cs`.
- Service: `JapaneseAI.BLL/Services/FlashcardService.cs`.
- Schema/factory: `JapaneseAI.DAL/Context/FlashcardsDbContext*.cs`; entities và migrations thư mục Flashcards.
- Setup an toàn test DB: `JapaneseAI.FlashcardsSetup`; biến môi trường `FLASHCARDS_TEST_CONNECTION`, factory từ chối database khác `japanese_ai_test_db`. `--check` chỉ kiểm tra migration; `--migrate` áp dụng migration Flashcards.
- Backend tests: `JapaneseAI.Flashcards.Tests` (10/10 pass, gồm 2 integration test PostgreSQL rollback transaction).
- Frontend: `src/api/flashcardsApi.ts`, `components/FlashcardComposer.tsx`, `components/Flashcards.css`, `pages/FlashcardPages.tsx`, tích hợp ReadingLookup và các trang detail.
- Frontend: 83/83 tests pass; production build pass; lint các file Flashcards/ReadingLookup pass.
- HTTP thực tế: tạo profile/cookie, lưu thẻ riêng, cross-profile 404, duplicate 409 đều pass; bộ thẻ QA đã xóa bằng API.
- UI theo Taste và theme học Nhật hiện có: giấy ấm, đỏ trầm/olive, mascot study-neko; desktop/mobile screenshots trong `.taste-skill/shots/flashcards-*.png` (ignored). Finish gate được ghi riêng trong `.taste-skill`; không coi bộ quy tắc marketing landing-page là chứng nhận chức năng ứng dụng.

## Chạy kiểm thử backend lại

PowerShell tại repository, đọc secret vào bộ nhớ, không in connection string:

```powershell
$flashcardSecrets = Get-Content (Join-Path $env:APPDATA 'Microsoft/UserSecrets/c2f6b6cf-9e0f-4276-ada8-43fd82ae3927/secrets.json') -Raw | ConvertFrom-Json
$env:FLASHCARDS_TEST_CONNECTION = $flashcardSecrets.'ConnectionStrings:FlashcardsConnection'
dotnet test JapaneseAI.Flashcards.Tests/JapaneseAI.Flashcards.Tests.csproj
Remove-Item Env:FLASHCARDS_TEST_CONNECTION
```

Không đặt connection string/key trong repo hoặc shell history.

## Taste finish gate

`GATE: OPEN 20 (rounds used up)`. Đã kiểm tra trực quan desktop 1440 và mobile 390. Không có waiver hoặc sửa checker. Đã sửa tương phản nội dung empty state.

Các điểm còn mở bên dưới chủ yếu áp quy tắc marketing landing-page vào ứng dụng học có sidebar và empty state. Giữ sidebar, header gọn, màn hình quản lý bộ thẻ theo yêu cầu sản phẩm. Không coi đây là Taste PASS. Chưa chạy perf audit hoặc stress-layout audit riêng cho các drawer; các luồng thao tác được kiểm tra bằng RTL và HTTP.

Theme: warm paper, đỏ trầm và olive, Manrope, mascot SVG hiện có; không thêm ảnh placeholder hoặc nội dung giả. Copy ngắn bằng tiếng Việt, tập trung thao tác tạo/học thẻ.

- [1440px] **FAIL nav** — `(the first screen)`: no nav bar across the top of the first screen (a header with the brand, the section links and the main action)
- [1440px] **FAIL button-styles** — `(one screen)`: 4 button styles on one screen: soft, fill #f5e8e1 ("Flashcards"); soft, fill #9f4038, outline #9f4038 ("＋ Tạo bộ thẻ"); soft, fill #fffdf8, outline #ded8cb ("Tạo bộ thẻ đầu tiên"); pill, fill #e2dfcf, outline #f7f4ed ("MA", in a mock); the odd ones out: "Tạo bộ thẻ đầu tiên", "MA"
- [1440px] **FAIL button-styles** — `(the page)`: 3 button styles on the page: soft, fill #f5e8e1 x1 ("Flashcards"); soft, fill #9f4038, outline #9f4038 x1 ("＋ Tạo bộ thẻ"); soft, fill #fffdf8, outline #ded8cb x1 ("Tạo bộ thẻ đầu tiên")
- [1440px] **FAIL empty-area** — `main#main-content > section.fc-empty`: 72% of the section is empty: 71% beside content that covers under half the container, in its 320px of rows (WARN over 35%, FAIL over 50%)
- [1440px] **WARN copy-headings** — `main#main-content > section.fc-empty > h2`: "Bộ thẻ đầu tiên của bạn" names no product, part, place or section (the one brand line a page may have)
- [1440px] **WARN copy-buttons** — `main#main-content > header.fc-page-heading > button.fc-primary.btn`: "＋ Tạo bộ thẻ" does not start with a verb (book, buy, try, start, get, see...) (and 1 more like it: "Tạo bộ thẻ đầu tiên")
- [1440px] **WARN copy-actions** — `(the page)`: the main action "Tạo bộ thẻ" does not read word for word the same in the closing section
- [1440px] **WARN nav-family** — `aside#app-sidebar`: the nav's links come in 2 sizes (14, 16px)
- [1440px] **WARN label-centre** — `aside#app-sidebar > nav.sidebar-nav > a.sidebar-link:nth-of-type(3)`: its label sits 72px off-centre (14px of room at the left, 86px at the right)
- [1440px] **WARN stranded-action** — `main#main-content > header.fc-page-heading > button.fc-primary.btn`: stands 627px across from the nearest text of its block ("Flashcards của tôi")
- [1440px] **WARN button-contrast** — `aside#app-sidebar > nav.sidebar-nav > a.sidebar-link:nth-of-type(3)`: the button "Flashcards" (#f5e8e1) stands only 1.04:1 off the ground around it: it reads as part of the ground, or as switched off
- [1440px] **WARN moment-none** — `(the page)`: a software page (--type) deals no moment: every kind carries one, two on a long page (moments.md)
- [1440px] **WARN skip-link** — `div#root > div.app-shell > a.skip-link`: the first Tab stop is "Đến nội dung chính", not a skip link: a keyboard user tabs through the whole nav on every visit
- [1440px] **WARN share-meta** — `head`: the head lacks og:title, og:description, og:image, twitter:card: a shared link shows no picture or title of its own
- [1440px] **FAIL hero-screen** — `main#main-content > header.fc-page-heading`: the hero ends at 231px on a 900px screen, 669px above the fold: it ends at the fold, 1px either way (SR-1)
- [1440px] **FAIL hero-screen** — `main#main-content > p.fc-profile-note`: 645px of the next section shows on the first screen (from 255px on a 900px screen): nothing below the hero shows at load (SR-1)
- [1440px] **FAIL section-height** — `main#main-content > p.fc-profile-note`: the section is 46px tall (0.1 screens), 854px short of one screen (900px): every section after the hero is one screen or two, 2px either way (SR-2)
- [1440px] **FAIL section-height** — `div#root > div.app-shell > div.app-main > footer.site-footer`: the section is 93px tall (0.1 screens), 807px short of one screen (900px): every section after the hero is one screen or two, 2px either way (SR-2)
- [1440px] **FAIL section-height** — `main#main-content > section.fc-empty`: the section is 408px tall (0.5 screens), 492px short of one screen (900px): every section after the hero is one screen or two, 2px either way (SR-2)
- [1440px] **FAIL section-height** — `main#main-content > section.fc-empty`: the section starts at 330px, 330px below the screen grid (0 x 900px): sections start on whole screens (SR-2)
- [1440px] **FAIL section-height** — `main#main-content > p.fc-profile-note`: the section starts at 255px, 255px below the screen grid (0 x 900px): sections start on whole screens (SR-2)
- [1440px] **FAIL section-height** — `main#main-content > header.fc-page-heading`: the section starts at 115px, 115px below the screen grid (0 x 900px): sections start on whole screens (and 1 more like it: "OhlaJapa.Từ điển · Ngữ p") (SR-2)
- [1440px] **FAIL section-height** — `div#root > div.app-shell > div.app-main > footer.site-footer`: the section's content does not fit it: its lowest content ends 69px below its top, past 21px (the section less 72px of bottom padding) (SR-2)
- [1440px] **FAIL section-height** — `main#main-content > section.fc-empty`: the section's content does not fit it: its lowest content ends 363px below its top, past 336px (the section less 72px of bottom padding) (SR-2)
- [1440px] **FAIL section-air** — `main#main-content > p.fc-profile-note`: the section shows no content: its content fills 0% of its 46px (55% or more) (SR-3)
- [1440px] **FAIL one-section** — `main#main-content > header.fc-page-heading > div > h1`: the screen at scroll 0px (stride 0) shows 116px of section 1 and the heading of section 1 whole and the content of 3 sections, over 24px each beside section 3: a screen shows one section (another may peek 8px, 24px WARN) (SR-4)
- [1440px] **FAIL one-section** — `main#main-content > header.fc-page-heading`: a <header> sits directly in <main>: every part of <main> is a <section> (SR-4)
- [1440px] **FAIL one-section** — `main#main-content > p.fc-profile-note`: a <p> sits directly in <main>: every part of <main> is a <section> (SR-4)
- [1440px] **FAIL container-edges** — `div#root > div.app-shell > div.app-main > header.site-header`: the nav's content runs 284px from the left and 36px from the right (read from its outermost blocks: no .wrap): the page's container starts at 248px; 284 and 36px are not one margin; the margin is 64-120px at 1440px (one container, equal margins, 2px either way) (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > header.fc-page-heading`: the content of section 1 runs 284px from the left and 36px from the right (read from its outermost blocks: no .wrap): the page's container starts at 248px; 284 and 36px are not one margin; the margin is 64-120px at 1440px (one container, equal margins, 2px either way) (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > section.fc-empty`: the content of section 3 runs 309px from the left and 61px from the right (read from its outermost blocks: no .wrap): the page's container starts at 248px; 309 and 61px are not one margin; the margin is 64-120px at 1440px (one container, equal margins, 2px either way) (and 1 more like it: "OhlaJapa.Từ điển · Ngữ p") (SR-6)
- [1440px] **FAIL container-edges** — `div#root`: a <div> at the top of the page, outside header.nav, main, footer.closing and nav.actionbar (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > header.fc-page-heading`: the section needs exactly one in-flow child .wrap (it has 2 in-flow children, 0 .wrap) (and 3 more like it: "Hồ sơ thử nghiệm trên tr", "Bộ thẻ đầu tiên của bạnT", "OhlaJapa.Từ điển · Ngữ p") (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > section.fc-empty > h2`: 1 text block starts on a left line at x 652, 404px from the container's left: text starts on the container's left, or on one split line (x 755, 856, 957) (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > section.fc-empty > h2`: the h2 starts 404px right of the container's left: every h1 and h2 starts on it, 2px either way (and 1 more like it: x 582) (SR-6)
- [1440px] **FAIL container-edges** — `main#main-content > section.fc-empty > h2`: "Bộ thẻ đầu tiên của bạn" is set centred across 1070px, over half the 1070px container: text that wide is set left (SR-6)
- [390px] **WARN orphan** — `main#main-content > header.fc-page-heading > div > p`: its last line holds only "bạn."

## Cập nhật popup và animation

Tạo/sửa/chuyển bộ thẻ trong popup giữa màn hình; Xem thẻ mở popup đầy đủ ví dụ/ghi chú. Xóa thẻ và xóa bộ dùng popup xác nhận, giữ popup khi lỗi API, hỗ trợ Escape, giữ focus và khóa cuộn nền. Lật thẻ 3D 480ms, hai mặt độc lập, tắt transition khi prefers-reduced-motion; chuyển sang thẻ khác đặt lại mặt trước.

## Luồng chọn/tạo bộ thẻ trước khi thêm từ

Không còn tạo bộ và lưu thẻ bằng cùng một lần submit. Khi chưa có bộ, nút Lưu thẻ và các trường nội dung bị khóa; người dùng nhấn Tạo bộ thẻ mới để mở đúng popup tên/mô tả dùng chung với trang Flashcards. Khi đã có bộ, vẫn có nút Tạo bộ thẻ mới. Lưu bộ xong quay lại nội dung từ đang thêm, tự chọn bộ mới; chỉ lưu thẻ khi nhấn Lưu thẻ riêng. Hủy hoặc tạo lỗi không lưu thẻ và không mất bản nháp. Icon sidebar đổi thành chồng thẻ kèm tia chớp.

## Reading selection — 2026-12-04

Trích văn bản từ text node gốc thay vì cloneContents để loại rt/rp ngay cả khi range bắt đầu hoặc kết thúc bên trong cách đọc. Bỏ chặn toàn bộ vùng chọn bắt đầu tại rt; vùng chỉ chứa furigana không mở popup và xóa prompt cũ. Giữ nguyên chữ được chọn một phần, không tự mở rộng sang cả từ. Cách tính ngữ cảnh dùng cùng bộ lọc với offset trước Unicode normalization. Nút Reading đổi thành Lưu từ kèm icon chồng thẻ/dấu cộng, giữ selection khi nhấn; nút Flashcard dùng cùng icon. Production build/lint pass; 92 tests toàn bộ pass, thêm 2 regression integration pass (tổng 94).
