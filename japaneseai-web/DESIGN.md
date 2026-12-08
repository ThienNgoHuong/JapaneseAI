# OhlaJapa — design system hiện tại

Đọc file này cùng `src/styles/tokens.css` trước khi sửa UI.

## Đường dẫn

| Từ repo root | Vai trò |
|---|---|
| `japaneseai-web/src/styles/tokens.css` | Nguồn giá trị dùng chung cho màu, font, spacing và radius |
| `japaneseai-web/src/main.tsx` | Import tokens đúng một lần, trước index.css |
| `japaneseai-web/src/index.css` | Reset và font nền dự phòng |
| `japaneseai-web/src/JapaneseTheme.css` | Quy tắc theme, selector và responsive của OhlaJapa |
| `japaneseai-web/src/App.css` | Bố cục và kiểu cơ bản của trang tra cứu |
| `japaneseai-web/src/components/*.css`, `src/pages/*.css` | CSS theo component/trang |
| `japaneseai-web/public/fonts/fonts.css` | @font-face và đường dẫn font local |
| `japaneseai-web/.agents/skills/design-taste-frontend/SKILL.md` | Skill UI dùng trong repo |
| `AGENTS.md` | Quy tắc dự án, đường dẫn tính từ repo root |

## Màu và font

Giao diện dùng nền giấy ấm, màu mực tối, đỏ dấu triện và xanh lá trầm. Các token semantic hiện hữu được giữ nguyên: `--paper`, `--surface`, `--soft`, `--line`, `--ink`, `--ink-soft`, `--muted`, `--accent`, `--accent-soft`, `--sage`. `--bg` và `--action` là alias tương thích.

Các màu phụ có tên `--color-*`, giữ nguyên sắc độ của trạng thái hover, selection, nguồn Reading, Flashcards và Auth. Không gom hai màu chỉ vì chúng gần giống nhau: việc đó sẽ thay đổi giao diện. Khi tạo UI mới, ưu tiên palette semantic hiện có trước khi thêm token phụ.

- Nội dung UI: `--font-text` (Manrope và fallback Nhật), `--font-display` alias.
- Romaji/số: `--font-mono` (DM Mono).
- Chữ Nhật dạng serif: `--font-japanese-serif`, `--font-kanji-serif`, `--font-mincho`; giữ đúng stack của từng vùng hiện tại.
- Font reset/dự phòng: `--font-system-sans`, `--font-japanese-sans`, `--font-serif`.
- Cỡ chữ/độ đậm/line-height: `--font-size-*`, `--font-weight-*`, `--line-height-*`.

Tên font trong @font-face giữ literal vì đây là khai báo font resource, không thay bằng var(). Không sửa font hoặc nội dung SVG/asset vendor chỉ để loại literal khỏi CSS.

## Spacing và radius

Token được trích từ CSS đang chạy, **không làm tròn theo một thang mới**. Hậu tố ghi chính xác giá trị và đơn vị:

```css
.example {
  color: var(--ink);
  background: var(--surface);
  font-family: var(--font-text);
  font-size: var(--font-size-14px);
  font-weight: var(--font-weight-600);
  line-height: var(--line-height-1-7);
  padding: var(--space-12px) var(--space-24px);
  gap: var(--space-8px);
  border-radius: var(--radius-8px);
}
```

`--space-0-75rem` giữ đơn vị rem; `--space-6vw` giữ đơn vị viewport. Margin âm dùng `calc(-1 * var(--space-...))`. Giá trị 0, auto, inherit, currentColor và transparent giữ nguyên.

Chiều rộng sidebar, kích thước minh họa, tọa độ stroke, breakpoint, phần trăm bố cục và animation không phải spacing scale; giữ tại selector phù hợp. `--page-gutter` vẫn là biến bố cục có override responsive, nhưng giá trị lấy từ spacing token. Không thay breakpoint bằng CSS var vì custom properties không dùng được trong điều kiện media query thông thường.

## Quy tắc sửa tiếp

1. Import tokens từ main.tsx, không import lặp ở từng component hoặc gán lại palette trong JapaneseTheme.css.
2. Dùng token cho màu, font và spacing đã có. Thêm token có tên và mục đích rõ ràng khi thật sự cần giá trị mới; không lén đổi giá trị của token cũ để sửa một component.
3. Giữ cascade và override responsive. Không thay đổi giá trị hoặc thứ tự selector khi chỉ refactor token.
4. Skill assets/scripts là mã bên ngoài, không sửa để vượt checker. Chỉ phần hướng dẫn tích hợp dự án trong SKILL.md trỏ về các file trên.
5. Khi kiểm tra, chạy build và tests phù hợp; với token refactor, đối chiếu khai báo CSS sau resolve var và ảnh trước/sau. Kết quả landing-page checker không thay thế kiểm tra ứng dụng đang chạy.

## Phân vai skill khi bảo trì ứng dụng

- ui-ux-pro-max phân tích trước: phân cấp, UX, accessibility và feedback; các gợi ý palette/font chỉ là tham khảo, không áp vào dự án.
- design-taste-frontend thực hiện sau: component/CSS và bố cục bám quyết định UX cùng token hiện có; kiểm tra giao diện và tương tác trước báo xong.
- AGENTS.md và tài liệu này ưu tiên cao hơn cả hai skill. Token và quyết định UX của Pro Max ưu tiên khi hai skill mâu thuẫn; cách triển khai thuộc Taste.
- Không áp phần landing page (hero marketing, scroll animation, GSAP, gate yêu cầu mỗi section một màn hình) cho trang học, Auth hoặc Admin.
- Kiểm tra ứng dụng theo routes/trạng thái, keyboard, responsive, i18n, tests và build. Giữ animation có chức năng như stroke order/flip và reduced-motion.
