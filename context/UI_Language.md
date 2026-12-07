GATE: FAIL 26 (round 1 of 3)

# JapaneseAI — UI Việt/Anh

Ngày: 2026-12-08.

Đã áp dụng một lựa chọn ngôn ngữ cho UI và nghĩa từ. Bộ chọn có cờ SVG local Việt Nam/Anh, nằm bên phải header của trang học và Auth. Lưu preference trên trình duyệt, cập nhật html lang và tiêu đề trang; không remount form hoặc tự fetch lại dữ liệu khi đổi ngôn ngữ.

UI copy nằm trong `japaneseai-web/src/i18n/messages.ts`; store/translate/hook tại `src/i18n/language.ts`. Dữ liệu học tập chỉ có một ngôn ngữ giữ nguyên, nghĩa từ dùng fallback theo từng sense. Tên người dùng, tên deck và nội dung Flashcard không được dịch bằng catalog UI.

Kiểm thử: 112 frontend tests pass; production build pass; lint module i18n và các tests đổi ngôn ngữ pass. Regression bao gồm header/sidebar/footer, signup giữ nguyên input, flag đổi đúng, fallback từng sense, và đổi nghĩa liên quan không gọi thêm API.

Đã xem ảnh login desktop 1440 và mobile 390; tên ngôn ngữ trên mobile đã sửa để không bị cắt. Ảnh QA nằm trong `.taste-skill/shots/i18n-login-*` (ignored). Không ghi database, chạy worker, commit hoặc push.

## Giới hạn kiểm tra Taste

Không tuyên bố toàn bộ design gate pass. Checker báo 26 findings trên layout form đăng nhập hiện tại: các yêu cầu hero một màn hình, CTA ở khối giới thiệu, moment/visual, .wrap và suy luận đường căn lề giữa hai cột. Nhiều finding dựa trên cấu trúc landing page; đợt này triển khai i18n và bộ chọn ngôn ngữ, không thay toàn bộ bố cục Auth để thỏa các quy tắc landing page. Không thêm waiver hoặc sửa script kiểm tra. Chưa chạy perf audit riêng hoặc chụp mọi trang học có đăng nhập.

Các finding còn mở (để đối chiếu, không coi là pass):

- **hero-fill** — main#main-content > section.auth-card "Chào mừng bạn trở lại": the next section shows on the first screen: it starts at 249px on a 900px screen (the hero ends at 808px)
- **flush** — main#main-content > aside.auth-welcome > img "img: study-neko.svg": its last line sits -598px above the rule on top of section.auth-card
- **spill** — main#main-content > aside.auth-welcome > div.auth-japan-scene > span.auth-mountain: runs 186px past the right edge of the panel it sits on (main#main-content > aside.auth-welcome > div.auth-japan-scene > span.auth-sun)
- **cta** — main#main-content > aside.auth-welcome: the hero has no button (the nav's does not count)
- **copy-headline** — main#main-content > aside.auth-welcome > h1 "Thêm một từ mới. Gần hơn với tiếng Nhật.": "Thêm một từ mới. Gần hơn với tiếng Nhật." does not name what is sold (japanese learning application, japanese, learning, application, from flags)
- **moment-none** — (the page): a software page (--type) deals no moment: every kind carries one, two on a long page (moments.md)
- **hero-screen** — main#main-content > aside.auth-welcome "学びの旅一歩ずつ · Mỗi ngày một bước tiếnThêm mộ": the hero ends at 808px on a 900px screen, 93px above the fold: it ends at the fold, 1px either way (SR-1)
- **hero-screen** — main#main-content > section.auth-card "ようこそ · OhlaJapaChào mừng bạn trở lạiEmai": 691px of the next section shows on the first screen (from 209px on a 900px screen): nothing below the hero shows at load (SR-1)
- **section-height** — div#root > div.auth-page > footer.auth-footer "© 2026 OhlaJapa · Học tiếng Nhật mỗi ngà": the section is 60px tall (0.1 screens), 840px short of one screen (900px): every section after the hero is one screen or two, 2px either way (SR-2)
- **section-height** — main#main-content > section.auth-card "ようこそ · OhlaJapaChào mừng bạn trở lạiEmai": the section is 534px tall (0.6 screens), 366px short of one screen (900px): every section after the hero is one screen or two, 2px either way (SR-2)
- **one-section** — h2#auth-title "Chào mừng bạn trở lại": the screen at scroll 0px (stride 0) shows 534px of section 2 and the heading of section 2 whole and the content of 2 sections, over 24px each beside section 1: a screen shows one section (another may peek 8px, 24px WARN) (SR-4)
- **one-section** — main#main-content > aside.auth-welcome "学びの旅一歩ずつ · Mỗi ngày một bước tiếnThêm mộ": a <aside> sits directly in <main>: every part of <main> is a <section> (SR-4)
- **one-section** — section.auth-card > form > fieldset > button.auth-submit.btn "Đăng nhập": a band: a box 85% of the section wide on a ground of its own that holds only text: the section's own ground is the band (SR-4)
- **container-edges** — main#main-content > aside.auth-welcome "学びの旅一歩ずつ · Mỗi ngày một bước tiếnThêm mộ": the content of section 1 runs 140px from the left and 715px from the right (read from its outermost blocks: no .wrap): 140 and 715px are not one margin; the margin is 64-120px at 1440px (one container, equal margins, 2px either way) (SR-6)
- **container-edges** — div#root > div.auth-page > header.auth-header "あ OhlaJapaNgôn ngữTiếng ViệtEnglish": the nav's content runs 86px from the left and 87px from the right (read from its outermost blocks: no .wrap): the page's container starts at 140px (one container, equal margins, 2px either way) (SR-6)
- **container-edges** — div#root "あ OhlaJapaNgôn ngữTiếng ViệtEnglish学びの旅一": a <div> at the top of the page, outside header.nav, main, footer.closing and nav.actionbar (SR-6)
- **container-edges** — div.auth-page > header.auth-header > label.meaning-language > span.language-control "Tiếng ViệtEnglish": a box runs 1196-1354px, outside the container lines of the nav at 140-725px: full width is for background layers and grounds only (and 23 more like it: "Tiếng ViệtEnglish", form > fieldset > label:nth-of-type(1) > input, fieldset > label:nth-of-type(2) > div.auth-password > input) (SR-6)
- **container-edges** — main#main-content > section.auth-card > a.auth-resend "Gửi lại email xác nhận": 1 text block starts on a left line at x 1012, 872px from the container's left: text starts on the container's left, or on one split line (x 394, 444, 495) (and 4 more like it: x 982, x 875, "Chào mừng bạn trở lại") (SR-6)
- **container-edges** — main#main-content > section.auth-card > p.auth-switch "Chưa có tài khoản? Đăng ký": "Chưa có tài khoản? Đăng ký" is set centred across 390px, over half the 585px container: text that wide is set left (and 1 more like it: "Gửi lại email xác nhận") (SR-6)
- **container-edges** — form > fieldset > label:nth-of-type(1) > input: a box over half the container wide runs 875-1265px, not on the container's lines at 140-725px (and 3 more like it: fieldset > label:nth-of-type(2) > div.auth-password > input, "Đăng nhập", "学びの旅") (SR-6)
- **row-lines** — form > fieldset > label:nth-of-type(1) > input: the <input> ends at 1265px, past the container's right line at 725px (SR-7)
- **row-lines** — fieldset > label:nth-of-type(2) > div.auth-password > input: the <input> ends at 1265px, past the container's right line at 725px (SR-7)
- **row-lines** — form > fieldset > div.auth-options > a "Quên mật khẩu?": "Quên mật khẩu?" ends at 1265px, past the container's right line at 725px (and 11 more like it: "Hiện", "Đăng ký", "Chào mừng bạn trở lại") (SR-7)
- **flush** — main#main-content > aside.auth-welcome > div.auth-japan-scene > span.auth-mountain: its last line sits 1px above the rule on top of section.auth-card
- **text-only** — main#main-content > section.auth-card "Chào mừng bạn trở lại": the closing section is only text: no picture, icon, mock or effect in it
- **container** — page: no .wrap

Nguồn skill: `japaneseai-web/.agents/skills/design-taste-frontend/SKILL.md`. Giữ palette/font hiện tại và dùng CSS variables cho selector; màu cờ theo quốc kỳ. Không dùng ảnh stock hoặc nội dung giả.
