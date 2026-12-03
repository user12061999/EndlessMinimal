# EndlessMinimal

Game idle chiến đấu 2D nhìn ngang, tiến quân từ trái sang phải theo phong cách Endless Frontier, hiển thị trong khung điện thoại dọc **9:16**.

## Chạy dự án

1. Cài **Unity 2022.3.62f3** bằng Unity Hub.
2. Clone repository và thêm thư mục dự án vào Unity Hub.
3. Chờ Unity tải package và import asset.
4. Mở `Assets/_Project/Scenes/CombatDemo.unity`, chọn tỉ lệ Game **9:16** và nhấn **Play**.

Menu **Berserk Idle → Prepare Combat Demo** chuẩn bị lại chiến trường, camera và các tham chiếu UI khi cần. Lưu scene sau khi dùng công cụ.

## Cơ chế hiện có

- Nhân vật tự tiến quân, tìm mục tiêu, lướt và đánh lan; quái xuất hiện phía trước và xếp hàng giao chiến.
- Nền trời, núi, rừng và mặt đất cuộn nhiều lớp; camera bám theo chiều ngang.
- Tích nộ, Berserk, liên kích bốn đòn và đòn kết liễu gây suy yếu.
- Farm quái, Auto Boss, tiến ải, boss cuồng nộ và Địa chấn có thể bị ngắt bằng choáng.
- Goblin, Skeleton và ba loại tinh anh: Thiết giáp, Cuồng bạo, Tái sinh.
- Sáu kỹ năng, dùng thủ công hoặc tự động; bốn chiến ý thay đổi cách xây dựng nhân vật.
- Nâng cấp bằng vàng theo x1 / x10 / Max, trang bị thay đổi ngoại hình và chỉ số, triệu hồi Gacha.
- Tự lưu, bản lưu dự phòng, thưởng offline và hồi sinh.

Chi tiết cơ chế và hướng dẫn kiểm thử nằm trong [GAMEPLAY.md](GAMEPLAY.md).

## Cấu trúc

- `Assets/Scripts`: logic chiến đấu, chỉ số, kỹ năng, trang bị, lưu dữ liệu và giao diện.
- `Assets/Editor`: công cụ chuẩn bị scene, xây danh mục trang bị và bake animation quái.
- `Assets/_Project`: scene, prefab và dữ liệu của game.
- `Assets/Resources/SideScroll`: các lớp nền của chiến trường nhìn ngang.
- `Packages` và `ProjectSettings`: package và cấu hình Unity cần để mở dự án.
- `Tests/Editor`: kiểm thử gameplay, scene, chiến đấu, nhìn ngang, chơi mô phỏng, chụp ảnh và build.

## Kiểm thử

Chạy các kiểm thử trong **bản sao dự án có `productName` riêng** để tách dữ liệu test khỏi tiến trình chơi. Chép các tệp C# từ `Tests/Editor` vào `Assets/Editor` của bản sao, sau đó chạy Unity batch mode với các entry point trong [GAMEPLAY.md](GAMEPLAY.md).

Bản nhìn ngang đã vượt qua bảy bộ kiểm tra, gồm **600 giây chơi mô phỏng**, chụp ảnh **1080×1920** và build **Windows x64**.

Cache Unity, log, bản build và cấu hình riêng của máy được bỏ qua bằng `.gitignore`. Unity sẽ tạo lại cache khi mở dự án.
