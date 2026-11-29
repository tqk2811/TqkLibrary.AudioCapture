# Backlog TqkLibrary.AudioCapture

Mục `[Cao]` xếp đầu. Xử lý xong mục nào thì xoá mục đó trong cùng commit với bản sửa.

### [Cao] `Capture_Read` làm mất dữ liệu khi buffer nhỏ hơn gói

- **Vấn đề**: `Capture_Read` lấy cả gói bằng `GetBuffer`, chỉ chép `min(bytesAvailable, bufferSize)` byte, rồi `ReleaseBuffer(numFramesAvailable)` cho cả gói. Phần dư bị bỏ, phía C# không hề biết.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioCapture.cpp:249-266`.
- **Vì sao**: người gọi `Stream.Read` với `count` nhỏ (vd 1024 byte) sẽ nhận âm thanh bị cắt và rè. Cần giữ phần dư lại trong context, hoặc chỉ release đủ số frame đã chép.
- **Ngày ghi**: 2026-11-30.

### [Cao] `AudioCaptureStream.Read` trả 0 khi chưa có gói, trái quy ước `Stream` (0 = hết luồng)

- **Vấn đề**: native trả 0 khi `GetNextPacketSize` bằng 0 (chưa có dữ liệu), và `Read` trả thẳng con số đó.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioCapture.cpp:240-243`, `TqkLibrary.AudioCapture/Streams/AudioCaptureStream.cs:46-66`.
- **Vì sao**: `Stream.CopyTo`/`CopyToAsync`, `StreamReader` và mọi consumer chuẩn hiểu 0 là EOF nên dừng ngay ở lần đọc đầu tiên. Người dùng phải tự viết vòng poll và không phân biệt được "chưa có dữ liệu" với "đã dừng". Nên chặn (chờ event `AUDCLNT_STREAMFLAGS_EVENTCALLBACK` hoặc sleep ngắn) cho tới khi có dữ liệu, chỉ trả 0 khi đã dừng/dispose.
- **Ngày ghi**: 2026-11-30.

### [Vừa] Kiểu trả về `bool` của C++ marshal sai sang C#

- **Vấn đề**: các hàm native trả `bool` C++ (1 byte, nằm ở `AL`), nhưng `DllImport` mặc định marshal `bool` là `BOOL` Win32 4 byte (đọc cả `EAX`). Ba byte trên có thể là rác nên có lúc `false` thành `true`.
- **Vị trí**: `TqkLibrary.AudioCapture/Native/NativeMethods.Capture.cs:15`, `TqkLibrary.AudioCapture/Native/NativeMethods.Endpoints.cs:17,20`, `TqkLibrary.AudioCapture/Native/NativeMethods.Sessions.cs:15,18`; khai báo native ở `TqkLibrary.AudioCapture.Native/AudioCapture.h:24`.
- **Vì sao**: `Capture_GetFormat` trả sai thì đọc các giá trị `out` chưa gán; hàm `Get*Id/Name` trả sai thì đọc buffer cũ của phần tử trước. Sửa bằng `[return: MarshalAs(UnmanagedType.I1)]` hoặc đổi native sang `BOOL`.
- **Ngày ghi**: 2026-11-30.

### [Vừa] `AudioCaptureStream` không có finalizer và không chống đua Dispose/Read

- **Vấn đề**: stream giữ `IntPtr` native nhưng không có finalizer hay `SafeHandle`, nên quên `Dispose` là rò `IAudioClient` (và capture vẫn chạy). Ngoài ra `Dispose` ở một thread trong khi thread khác đang `Read` sẽ `delete` context mà native vẫn đang dùng (use-after-free). Lớp `BaseAudioNative` có finalizer nhưng không được lớp nào dùng.
- **Vị trí**: `TqkLibrary.AudioCapture/Streams/AudioCaptureStream.cs:11,76-85`, `TqkLibrary.AudioCapture/BaseAudioNative.cs:9-64`.
- **Vì sao**: luồng đọc audio thường chạy ở thread riêng và bị dừng từ UI thread, nên kịch bản đua này dễ gặp. Nên dùng `SafeHandle` (đếm tham chiếu chặn giải phóng khi đang gọi) hoặc lock, và xoá/dùng lại `BaseAudioNative`.
- **Ngày ghi**: 2026-11-30.

### [Vừa] Gói có cờ `DATA_DISCONTINUITY` bị ghi đè bằng im lặng

- **Vấn đề**: `Capture_Read` zero-fill khi có `AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY`, dù theo tài liệu WASAPI gói đó vẫn chứa dữ liệu hợp lệ. Chỉ cờ `AUDCLNT_BUFFERFLAGS_SILENT` mới cần thay bằng im lặng.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioCapture.cpp:256-260`.
- **Vì sao**: sau mỗi lần glitch là mất thêm một gói audio thật.
- **Ngày ghi**: 2026-11-30.

### [Thấp] Buffer WASAPI chỉ 20ms trong khi đọc theo kiểu poll

- **Vấn đề**: `Initialize` dùng `hnsBufferDuration = 200000` (20ms) và không dùng event callback. Consumer poll chậm hơn khoảng 20ms (GC, ghi file) là buffer tràn và mất dữ liệu.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioCapture.cpp:110,138`.
- **Vì sao**: nên tăng buffer (vd 100-200ms) hoặc chuyển sang chế độ event.
- **Ngày ghi**: 2026-11-30.

### [Thấp] `CoInitializeEx` mỗi lần gọi mà không `CoUninitialize`

- **Vấn đề**: `EnsureCoInitialized` được gọi ở đầu mọi hàm Create/Start, nhưng không có lần `CoUninitialize` tương ứng (`CoUninitializeIfStarted` không được dùng).
- **Vị trí**: `TqkLibrary.AudioCapture.Native/COMHelper.h:4-12`.
- **Vì sao**: số lần init của COM trên thread cứ tăng mãi; đồng thời thread của caller bị âm thầm biến thành MTA, có thể làm hỏng code COM STA mà caller định khởi tạo sau đó.
- **Ngày ghi**: 2026-11-30.

### [Thấp] Rò chuỗi `GetDisplayName` khi chuỗi rỗng

- **Vấn đề**: `CoTaskMemFree(pwszDisplayName)` chỉ được gọi khi chuỗi khác rỗng; với chuỗi rỗng (thường gặp) thì bộ nhớ đã cấp không được giải phóng.
- **Vị trí**: `TqkLibrary.AudioCapture.Native/AudioSessionEnum.cpp:48-51`.
- **Vì sao**: mỗi lần liệt kê session lại rò một ít bộ nhớ.
- **Ngày ghi**: 2026-11-30.

### [Thấp] Chưa có test tự động

- **Vấn đề**: repo chỉ có `ConsoleTest` tương tác bằng menu, không có project test.
- **Vị trí**: `ConsoleTest/Program.cs`.
- **Vì sao**: các lỗi ở trên (cắt gói, trả 0, marshal `bool`) đều test được bằng một test đọc vài giây từ endpoint mặc định.
- **Ngày ghi**: 2026-11-30.
