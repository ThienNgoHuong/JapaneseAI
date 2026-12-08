# Detail pages — quyết định UX trước triển khai

- Theo AGENTS.md/DESIGN.md: ui-ux-pro-max phân tích, Taste thực hiện; giữ nguyên tokens, palette và font, không landing effects.
- Vocabulary: header identity và action ở góc phải; vùng dữ liệu gồm cột cách viết/âm đọc và cột nghĩa rộng hơn. Không dùng spacer tạo khoảng trống giả. Ví dụ tách khỏi section nghĩa để chiếm toàn chiều rộng nội dung.
- Kanji: action góc trên phải, chỉ giữ JLPT và số nét trong metadata. Related Kanji dùng cả item như liên kết chọn, `aria-current=page`, viền/nền/dấu check; không in “đang xem”. Nút xem nét là control riêng, không lồng button vào link.
- Từ vựng chứa Kanji: 2 tile mỗi hàng ở desktop/tablet, một cột khi viewport quá hẹp để đọc nghĩa.
- Ví dụ chung: đánh số từng câu, cột Nhật và cột bản dịch song song khi đủ rộng; xếp dọc trên mobile. Giữ furigana/highlight/nguồn, các trạng thái loading/empty/error và dữ liệu hiện hữu.
- Add Flashcard toàn app: chồng thẻ + dấu cộng, nhãn ngắn Flashcard, sắc accent sẵn có, hit area tối thiểu 44px; giữ aria-label/title và popup/owner/source hiện tại. Edit button không đổi nghiệp vụ.
- Xác minh: tests/build, selected state và bỏ Grade/Frequency, vị trí/layout trên 1440/768/390/320, ảnh & tương tác QA fixtures; không ghi DB.

## Kết quả triển khai

- Header card Vocabulary và Kanji có action Flashcard ở góc trên phải. Vocabulary dùng facts/meanings hai vùng khi rộng; ví dụ là card riêng toàn chiều rộng phần nội dung chính.
- Related Kanji dùng link cả item, selected nền/viền/check và aria-current; không in marker đang xem. Grade/Frequency chỉ bỏ khỏi UI card, không sửa API/database.
- Lưới từ vựng Kanji đo được 2 cột ở 1440/768 và 1 cột ở 390/320. Ví dụ Nhật–Việt dùng cùng component, hai cột khi đủ rộng và xếp dọc ở mobile.
- Nút add Flashcard chung có icon chồng thẻ + dấu cộng/sparkle, nhãn Flashcard, màu accent và focus/hover/reduced-motion; giữ nguyên popup/source/ownership.
- **116 tests pass**, build thành công. Regression selected state được bổ sung vào dictionary-requests; các tests Flashcards/Reading hiện có vẫn pass.
- Browser QA 20 lượt với fixtures: Vocabulary/Kanji/Grammar/Reading ở 1440, 768, 390, 320, thêm các tương tác popup/menu/reading lookup/admin/study. Không overflow, ảnh lỗi, runtime exception hoặc button nhỏ trong vùng kiểm tra; action đo nằm đúng góc phải.
- Đã xem ảnh desktop/mobile và crop riêng example/word grid. Kết quả máy đọc: `context/detail-ui-browser.json`; ảnh ignored: `japaneseai-web/.taste-skill/application-review/`.
- tokens.css hash giữ nguyên, CSS mới không tham chiếu token thiếu. Không ghi DB, bật worker hoặc commit/push. QA dùng dữ liệu minh họa cục bộ, chưa smoke lại với tài khoản/DB thật.

## Điều chỉnh theo phản hồi tiếp theo

Trả Related Kanji về danh sách hàng gọn như ban đầu; toàn bộ hàng là link. Không viền nổi/check/nhãn đang xem, không xem nét inline. Hover/focus đổi nền toàn hàng; selected giữ nền accent-soft và aria-current. Nét viết chính ở Kanji detail vẫn giữ nguyên.
