# Kana audio — folder 2, 2026-12-04

Nguồn hiện tại: https://github.com/Kuuuube/kana-quiz-sounds/tree/master/audio/2

- Đã thay 71 sound key dùng cho 142 ô Hiragana/Katakana trong `japanese_ai_test_db` qua `ScriptsConnection` hiện tại. Không đổi schema hoặc database chính.
- Revision cố định: `85b04001d6c45ac0c68a4e78b0493460e275cd1a`. 69 file MP3 khác nhau, dùng chung giữa hai hệ chữ; `di → ji`, `du → zu` vì folder 2 không có file riêng cho hai cách viết này. Ghi chú phát âm hiện có được giữ nguyên.
- Giữ MP3 nguyên byte, không tổng hợp giọng nói hoặc ghép audio. Mọi file đã được giải mã kiểm tra; hash của URL phát đổi nên không dùng cache âm cũ.
- Source README ghi folder 2 là giọng nữ từ Let's Dango. Metadata giữ người tổng hợp Kuuuube, nguồn Let's Dango và ghi rõ chưa xác định nghệ sĩ thu âm. Repo khai báo GPL-3.0; đây là khai báo ở cấp repository, không phải xác nhận độc lập giấy phép của bên thu âm. Không gắn nhãn public domain/CC0 cho nguồn mới.
- Copy `LICENSE` và `audio/README.md` được lưu tại `data/script-audio/sources/kana-quiz-sounds-<revision>/`. Link từng file và LICENSE có trong metadata/“Nguồn audio” trên web.
- Audio, bản nguồn, archive cache và manifest đều nằm trong `data/script-audio/`, được ignore khỏi Git. Manifest cũ được giữ ở `manifest.backup-<timestamp>.json`; MP3 cũ không bị xóa.
- `data/script-audio/manifest.folder2.json` là manifest nguồn mới; `manifest.json` đã được cập nhật sau khi import thành công. `progress.json`: Completed, 71/71, failed 0.

## Tải/import lại

```powershell
powershell -ExecutionPolicy Bypass -File tools/start-scripts-audio.ps1
```

Launcher đã đổi sang `tools/scripts/fetch_kana_folder2.py`; dùng cùng job.lock với downloader cũ, không chạy đồng thời. Chỉ áp dụng sau khi đủ 71 mappings, decode và validate toàn bộ file. Import theo transaction; không chạy migration hoặc worker AI.

## Kiểm thử và sử dụng

- 14 backend tests pass, gồm PostgreSQL integration test về import lặp lại và mapping hai bảng chữ dùng chung audio.
- 4 Python tests pass; 13 frontend tests về Scripts/Kana pass; frontend build và lint pass.
- Ctrl+F5 trên web → Japanese Scripts → Hiragana/Katakana → nhấn icon loa. Giữ giao diện icon nhấn để phát, không thêm thanh player.
- Có 71/71 audio cho mỗi bảng; âm ghép trong repository nguồn chưa được đưa vào bài học mới trong thay đổi này.
