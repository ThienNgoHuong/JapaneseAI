# Cách viết Hiragana / Katakana — 2026-12-01

Đã thêm vào card chi tiết chữ tại `/scripts/hiragana` và `/scripts/katakana`.

- Đủ 142 chữ hiện có: 71 Hiragana + 71 Katakana, gồm âm cơ bản, âm đục và âm bán đục.
- Chọn chữ, nhấn **Viết mẫu** để xem hoạt ảnh đúng thứ tự; **Nét tiếp theo** để xem từng nét.
- Có tạm dừng/tiếp tục, viết lại từ đầu, tốc độ 0.5× / 1× / 2× và lưới căn chữ.
- Đổi chữ/nhóm/hệ chữ sẽ hủy tải/hoạt ảnh cũ và đặt lại tiến trình. Không tự chạy hoạt ảnh khi mở trang. Nếu người dùng bật reduced motion, nút viết mẫu hiển thị ngay toàn bộ chữ.
- Audio vẫn chỉ dùng nút loa, không có native playback bar.

## Nguồn và dữ liệu local

Nguồn: https://github.com/parsimonhi/animCJK , commit `5bcfadee2ecdea8f87bea22fef6985017b116191`, thư mục `svgsJaKana`.

Chọn quyền phân phối Kana SVG theo LGPL-3.0-or-later như upstream cho phép. Copyright: AnimCJK 2016–2026 FM-SH. UI có attribution, link giấy phép và SVG nguồn; không áp giấy phép của Kana này cho những asset Kanji khác.

- `japaneseai-web/public/kana-strokes/original/*.svg`: 142 SVG gốc, giữ nguyên thông báo bản quyền.
- `public/kana-strokes/<decimal-codepoint>.json`: hình nét và đường hoạt ảnh đã trích xuất. Chỉ render các chuỗi path bằng thuộc tính React; không inject SVG markup, chạy script hay CSS từ upstream.
- `manifest.json`: source revision, số nét và SHA-256 từng SVG.
- `SOURCE.md`, `COPYING.txt`, `LGPL-3.0.txt`, `GPL-3.0.txt`: nguồn và giấy phép kèm dữ liệu.
- `tools/scripts/fetch_kana_strokes.py`: tải snapshot cố định, kiểm tra character/viewBox/geometry và tạo JSON; có cache nguồn đã tải. Lệnh tạo lại: `python tools/scripts/fetch_kana_strokes.py`.

Dữ liệu vector nhỏ được giữ trong repository và copy vào build frontend. Không cần CDN lúc xem, không dùng AI, không thêm bảng hay ghi database; không đổi/dừng worker audio, dịch AI hoặc Reading.

Nguồn có một số nét được vẽ bằng nhiều mảnh (ví dụ nét 3 của あ). Transformer nhóm các mảnh theo cùng thời điểm nguồn để không đếm thành nét thừa; các mảnh cùng nét chạy đồng thời.

## Code và kiểm tra

- `src/api/kanaStrokeApi.ts`: GET local có cache và AbortSignal.
- `src/components/KanaStrokeOrder.tsx` / `.css`: canvas SVG, clip paths riêng mỗi instance, playback, từng nét và reduced motion.
- `src/pages/ScriptsPages.tsx`: hiển thị cách viết dưới nút audio của chữ đang chọn.
- 3 Python tests qua: đủ 142 chữ và geometry khớp SVG, số nét của あ/パ, từ chối sai character.
- 69 frontend tests qua, gồm 4 bài kiểm tra mới: step-by-step, tạm dừng/tiếp tục/reset, reduced motion/retry/source credit, hủy kết quả tải cũ.
- Build frontend và lint các file thay đổi đều qua.
- Chrome trên frontend/API đang chạy: あ 3 nét, い 2 nét, ア 2 nét, パ 3 nét; hoạt ảnh hoàn tất và nút từng nét hoạt động; mobile 390px không tràn ngang. Không còn alert lỗi.

Test web: Ctrl+F5 → Japanese Scripts → Hiragana hoặc Katakana → chọn chữ → **Viết mẫu**. Không cần restart API hoặc chạy migration.

## Playback update

Kana now automatically animates once at fixed 1x speed when selected. A replay icon is positioned at the top-right inside the writing frame; the speed/step/pause controls have been removed. Reduced-motion preference and cleanup on character changes are preserved. Verified with 13 focused frontend tests and a production build.

