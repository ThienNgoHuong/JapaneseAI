# Kanji Scripts — toàn bộ database (2026-12-01)

Yêu cầu mới thay thế giới hạn chỉ hiển thị 2.211 chữ Hanabira: lưới ở `/scripts/kanji` và `/kanji` dùng toàn bộ bảng `Kanjis`, phân nhóm theo `JlptLevel` đang lưu.

- N5: **107**, N4: **174**, N3: **524**, N2: **653**, N1: **10.643**, chưa phân cấp: **1.007**. Tổng **13.108** tại thời điểm kiểm tra.
- `level=0` là nhóm chưa phân cấp: null hoặc giá trị JLPT ngoài 1–5. Không sửa các giá trị này.
- Số lượng tab lấy từ kết quả GROUP BY trên database, không dùng số lượng cố định của Hanabira. Mỗi chữ hiện đúng một nhóm, không lọc theo membership nguồn.
- Phân trang bằng SQL, 80 chữ/lần từ frontend, limit API tối đa 100. Không tải toàn bộ nghĩa/âm đọc của 13.108 chữ vào bộ nhớ cho mỗi request. Bỏ giới hạn offset 2.500 cũ; N1 đã kiểm tra offset 3.000 và vẫn trả đúng dữ liệu.
- Sort mặc định theo `Frequency` (chưa có tần suất xếp sau), rồi ID; sort số nét có ID làm tie-breaker. Mỗi trang có thứ tự ổn định.
- Search theo chữ, nghĩa Anh/Việt và âm đọc trong cấp hiện tại; chuẩn hóa NFKC đầu vào và escape ký tự LIKE (`%`, `_`, backslash).
- Dưới chữ vẫn là **âm Hán Việt**. Nút đổi sang âm Nhật vẫn hoạt động. Giữ card từ vựng, chi tiết và cách viết Kanji hiện tại.
- `/kanji` giữ query riêng `studyQ` cho lưới để tránh điều hướng tự động của ô tra cứu từ điển phía trên; `/scripts/kanji` dùng `q`.

## Code

- `JapaneseAI.DAL/Repositories/KanjiStudyRepository.cs`: PageAsync dùng DB để đếm, tìm, sort, Skip/Take và Include các quan hệ của trang đã chọn.
- `JapaneseAI.DAL/Repositories/Interfaces/IKanjiStudyRepository.cs`: page DTO nội bộ và contract mới.
- `JapaneseAI.BLL/Services/KanjiStudyService.cs`: validation, chuyển DTO, các nhóm N5–N1 và 0. Không phụ thuộc `HanabiraKanjiCatalog` nữa.
- `japaneseai-web/src/components/KanjiStudy.tsx`: metadata count động, nhóm chưa phân cấp, nguồn đọc DB và label sort mới.
- `japaneseai-web/src/pages/KanjiPage.tsx`: cập nhật mô tả lưới toàn DB.

Không thay schema/migration, không ghi dữ liệu DB chính, không chạy importer hoặc LLM và không dừng/restart worker. Bộ snapshot Hanabira và importer JLPT vẫn được giữ để bảo trì nguồn; chính sách ghi cấp theo nguồn đã được cho phép trước đó không thay đổi trong lần sửa giao diện này.

## Kiểm tra

- **10 .NET tests qua**, không skip, gồm PostgreSQL TEMP tables rollback: chữ ngoài Hanabira, group count, null/invalid JLPT, trang không trùng, sort, tìm âm đọc/nghĩa và wildcard literal. Các bài kiểm tra importer/rollback cũ vẫn qua.
- **70 frontend tests qua**; API/frontend build và lint file thay đổi qua.
- API QA kết nối main ở chế độ **read-only**, xác nhận tổng 13.108 và count 6 nhóm, offset N1 3.000 không bị cắt.
- Chrome QA: N5 tải 80 → 107, có đủ **28 chữ ngoài Hanabira**; N1 80 → 160 không trùng; nhóm chưa phân cấp có dữ liệu; mobile 390px không tràn ngang.
- Đã đóng API/web/browser QA riêng; không thay đổi tiến trình API gốc hay worker.

## Sử dụng

Vì lần này có thay đổi backend, **Stop riêng phiên API đang chạy rồi F5 một lần**, tránh chạy hai API trên cổng 7161. Sau đó Ctrl+F5 trình duyệt và vào Japanese Scripts → Kanji. Không cần migration hay chạy lại worker.

```text
GET /api/kanji-study?level=5&limit=80&offset=0
GET /api/kanji-study?level=1&limit=80&offset=3000
GET /api/kanji-study?level=0&limit=80&offset=0
```

SQL đếm đối chiếu (chỉ đọc):

```sql
SELECT CASE WHEN "JlptLevel" BETWEEN 1 AND 5 THEN "JlptLevel" ELSE 0 END AS level,
       COUNT(*) AS count
FROM "Kanjis"
GROUP BY 1
ORDER BY 1 DESC;
SELECT COUNT(*) FROM "Kanjis";
```
