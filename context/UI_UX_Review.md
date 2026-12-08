# OhlaJapa — rà soát UI ứng dụng

Ngày: 2026-12-08. Trình tự: ui-ux-pro-max phân tích trước → design-taste-frontend triển khai sau.

## Thẩm quyền và phạm vi

AGENTS.md và DESIGN.md thắng cả hai skill. Giữ nguyên tokens.css, palette và font. UX Pro Max quyết định ưu tiên thông tin, thao tác, accessibility, loading/empty/error; Taste quyết định component, CSS và bố cục triển khai theo các quyết định đó. Không dùng hero marketing, scroll animation, GSAP hoặc landing-page finish gate để đánh giá form/trang học.

## Phân tích trước triển khai

Nguồn: đọc routes, page/component/CSS hiện tại; UX Pro Max Quick Reference và truy vấn local `error recovery empty loading` (ux), `keyboard focus modal forms` (react). Không sinh hoặc persist design system thay thế.

| Trang / nhóm | Phát hiện và quyết định UX |
|---|---|
| Shell, header, sidebar, footer | Chữ 10–12px xuất hiện nhiều; header mobile có thể chật. Tăng cỡ nội dung và nhãn, giữ 44px cho thao tác chính, cho tên/nhãn wrap; phân biệt trạng thái active bằng cả nền/viền/weight. |
| Search Vocabulary / Kanji | Giữ Enter/search hoạt động độc lập gợi ý; gợi ý không giành trọng tâm. Thu nhỏ khối giới thiệu, ưu tiên ô tìm kiếm. Lỗi cần có retry ngay tại chỗ. |
| Vocabulary / Kanji detail | Nội dung nghĩa là ưu tiên; tách metadata/âm đọc. Sidebar liên quan xuống dưới trên mobile, không làm hẹp nội dung chính. Thêm retry cho lỗi tải detail. |
| Hiragana / Katakana | Giữ audio icon và viết tự động; nút và nhóm âm đủ lớn. Cho grid/nội dung chi tiết xếp dọc trên mobile, chú thích đọc được. Không thêm autoplay audio. |
| Kanji study | Grid theo nội dung, nhãn Hán Việt không bị ép nhỏ/cắt mất trên mobile. Bộ lọc wrap và trạng thái chọn rõ. |
| Grammar list / detail | Cấp JLPT dễ chọn, số lượng không lấn nhãn. Dòng đọc hữu hạn, typography tách formation/explanation/examples. Giữ context khi quay lại. |
| Reading list / detail | Bộ lọc co giãn, ảnh có kích thước ổn định. Dòng văn bản không quá dài; tools wrap trên mobile, không che nội dung. Giữ ruby, selection lookup và thêm Flashcard. |
| Flashcards list / deck / study | Hành động chính rõ; sửa/xóa phụ và có xác nhận. Popup focus trap đã có, tiếp tục giữ. Tăng hit area, mặt trước/sau không lộ nội dung ẩn qua screen reader. |
| Login / Signup / Confirm / Check email / Forgot / Reset | Form là nội dung chính, có h1 thật trên mobile. Sai confirm password cần aria-invalid, mô tả lỗi cạnh trường; thao tác async có thông báo. Giữ header/footer, không thêm hero. |
| Quiz | Trang mới chỉ có tiêu đề. Dùng trạng thái chưa triển khai có giải thích và đường quay về học; không giả nút bắt đầu hoặc tính năng chưa có. |
| Admin review | Rõ preview/ghi test; giữ tất cả guard. Hàng chờ/detail xếp dọc trên mobile. Thêm retry hàng chờ và aria cho trạng thái; không bật ghi/autoapprove. |
| Loading / error / empty dùng chung | Loading có spinner và text đọc được; lỗi có role=alert và retry; empty có giải thích cùng hành động phù hợp. Không dùng chuyển động trang để che thời gian tải. |

## Kế hoạch triển khai Taste

1. Bổ sung lớp CSS ứng dụng dùng token hiện hữu, ưu tiên nội dung học và responsive 320–1440px.
2. Chuẩn hóa feedback/placeholder và cải thiện Auth, retry detail, Admin và keyboard/semantics của các vùng liên quan.
3. Gỡ motion marketing global; giữ flip thẻ và nét viết có ý nghĩa, tôn trọng reduced motion.
4. Kiểm tra tests/build, kiểm tra token hash; xem từng route và trạng thái bằng dữ liệu QA cục bộ, không ghi DB thật. Báo rõ giới hạn nếu kiểm tra chưa đủ.

## Kiểm chứng

Đã hoàn tất triển khai và kiểm tra theo quyết định ở trên.

- **116 frontend tests pass**, production build pass; lint các component logic mới và tests UX pass. Không tuyên bố lint toàn repo đã sạch các lỗi lịch sử.
- Browser QA: **70 lượt Việt + 16 lượt Anh** (27 route/trạng thái cơ bản trên desktop 1440/mobile 390; thêm các trang trọng điểm ở 320 và 768, và các kiểm tra tương tác).
- Không thấy tràn ngang, ảnh bị hỏng hoặc exception JavaScript trong các lượt QA. Các nút đang hoạt động được đo trong main đạt ít nhất khoảng 44px; đã sửa nút xem nét/replay còn nhỏ sau lượt đầu.
- Xem ảnh riêng và contact sheets cho Auth, Search/detail, Scripts, Grammar, Reading theo 3 nguồn, Flashcards/deck/study, Quiz, Admin, empty/error/loading. Sửa thêm kiểu nút feedback, độ rộng nút tìm trong deck và caption Nhật sau xem ảnh.
- Kiểm tra popup sửa deck và composer: mở đúng, focus nằm trong dialog, đóng bằng Escape; menu mobile mở/đóng; đổi ngôn ngữ đổi cờ; Reading selection mở nút tra rồi hiển thị nghĩa; Admin mở detail với nút ghi không xuất hiện khi canSave=false; flip thẻ ẩn mặt không hiện khỏi accessibility tree.
- `tokens.css` SHA-256 trước/sau giống nhau. Không đổi palette/font hoặc thêm dependency. Các quy tắc mới nằm trong `src/styles/application.css`, import sau theme; feedback dùng `src/components/PageFeedback.tsx`.
- Đã gỡ CSS/JS motion marketing khỏi index.html. Giữ code/asset vendor nguyên vẹn, không xóa chúng; giữ animation có chức năng của stroke order và flip, cùng reduced motion.

### Tái chạy QA không dùng DB

Từ thư mục `japaneseai-web`, mở hai terminal:

```powershell
node tools/ui-review-server.mjs
# Terminal khác:
node tools/ui-review-browser.mjs
# Kiểm tra Anh trên điện thoại:
node tools/ui-review-browser.mjs --only=signup,search,hiragana,grammar-list,reading-detail,study,admin --widths=320,390 --locale=en
```

Server QA bind 127.0.0.1:5277, không proxy Backend, chỉ trả fixtures GET, từ chối mutation. Không dùng tài khoản thật, không ghi DB, không bật worker/autoapprove. Fixture media dùng minh họa local để thử khung ảnh; không phải bài/ảnh nguồn thật. Các module stroke được thay trong bộ nhớ của QA server, không sửa code production.

Kết quả máy đọc: `context/ui-browser-review.json`, `context/ui-browser-review-en.json`, `context/ui-review-tests.json`. Ảnh/profiles QA ở `japaneseai-web/.taste-skill/application-review/` và ignored khỏi Git. Browser đóng theo process do công cụ tạo.

### Giới hạn

- Đây là review ứng dụng web và QA với fixtures, không phải chứng nhận WCAG hoặc kiểm tra screen reader thủ công đầy đủ.
- Các routes đều được kiểm tra 1440/390; 320/768 và bản Anh là tập trang trọng điểm, không khẳng định đã chụp mọi tổ hợp viewport/ngôn ngữ.
- Không chạy lại smoke với tài khoản/DB thật, SMTP thật hoặc phát audio thật trong đợt này; giữ các regression hiện có cho những luồng đó.
- Không thay nghiệp vụ Auth/Flashcards/Reading/Admin hoặc guard ghi. Quiz vẫn chưa có chức năng, chỉ có trạng thái giải thích và link học thật.
- Không chạy landing-page gate/hero/GSAP, theo yêu cầu người dùng. Không commit/push.
