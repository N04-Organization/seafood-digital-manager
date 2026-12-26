# Quy tắc phối hợp dự án Seafood Digital Manager

Dự án sử dụng mô hình 2 tệp tách biệt trên Google Drive (liên kết bằng `.gdoc`, tuyệt đối không sửa trực tiếp file `.gdoc`):

1. **Đọc yêu cầu từ Gemini (`from-gemini.md.gdoc`)**
   - Google Doc ID: `1w9BZv89cMR17mOnQrDYVquC7w19TfmxKW8O2Q0vC1us`
   - Chỉ đọc (`gdocs readonly read 1w9BZv89cMR17mOnQrDYVquC7w19TfmxKW8O2Q0vC1us --comments=false`), **không ghi** vào tệp này.
   - Đọc khi bắt đầu đầu việc mới hoặc khi người dùng báo có spec/review mới từ Gemini.

2. **Cập nhật báo cáo & trạng thái code (`from-antigravity.md.gdoc`)**
   - Google Doc ID: `1Tkv61gV-6VjFkaU_n6D6jKf7y_fRJrzhE6foEj8zBfU`
   - Sau mỗi đầu việc hoàn thành hoặc thay đổi mã nguồn/cấu hình trong repo này, **luôn cập nhật** mục **Báo cáo & Trạng thái Code** bằng `gdocs`:
     `gdocs mutate batch 1Tkv61gV-6VjFkaU_n6D6jKf7y_fRJrzhE6foEj8zBfU --md "..."`
   - Ghi theo định dạng `### YYYY-MM-DD — Antigravity` kèm tóm tắt việc đã làm, kết quả build/test (nếu có), lỗi phát sinh và lưu ý cho Gemini.
