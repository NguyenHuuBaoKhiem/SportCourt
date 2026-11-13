# Brief thiết kế SportCourt

Thiết kế lại trang khách SportCourt bằng Razor Views và Bootstrap. Dùng tiếng Việt, nền xanh đen, ánh sáng hổ phách và ảnh thể thao chân thực. Trang chủ ưu tiên hai thao tác chính là tìm sân và tra cứu đơn.

- Hero phủ trọn màn hình. Dùng góc nhìn rộng của cụm sân dưới đèn, đặt tiêu đề và nút thao tác trên vùng ảnh tối bên trái. Hiển thị số bộ môn, sân hoạt động và đơn đã hoàn thành từ dữ liệu hiện tại.
- Khi cuộn, phần gallery nền tối đi lên che dần hero. Dàn hai ảnh cho mỗi môn theo bố cục so le. Ảnh quảng bá cho thấy sân và dụng cụ. Ảnh thi đấu thay đổi tỷ lệ và vị trí theo tiến độ cuộn, với hướng chuyển động riêng cho từng môn.
- Nối từng môn với bộ lọc sân tương ứng. Sau gallery là danh sách sân đang hoạt động, cách đặt sân, câu hỏi thường gặp và liên kết tra cứu.
- Dùng chung hệ màu và điều hướng cho danh sách, chi tiết, lịch trống, đặt sân, tra cứu đơn, thanh toán cọc và kết quả VNPay. Các biểu mẫu đi qua controller hiện có. Giao diện đọc được trên điện thoại và tôn trọng tùy chọn giảm chuyển động.

## Bộ prompt ảnh

Dùng ImageGen tích hợp để tạo ba ảnh nguồn, sau đó cắt hai ảnh lưới và lưu các ảnh dùng trên web dưới dạng JPEG.

- **Hero** — Ảnh kiến trúc thể thao 16:9 ở Việt Nam. Chụp góc cao chéo qua một cụm sân bóng đá mini, sân rổ và sân lưới ngoài trời sau cơn mưa. Đặt sân và đèn hổ phách ở hai phần ba bên phải. Dành phần tối bên trái cho tiêu đề. Giữ độ hạt phim 35 mm nhẹ, vạch sân đúng phối cảnh và chất liệu mặt sân ướt.
- **Ảnh quảng bá** — Lưới 3×2 với sáu khung ảnh độc lập, không viền và không khoảng trống. Hàng trên lần lượt là bóng đá trên cỏ dưới đèn, bóng rổ nhìn từ trên cao trên mặt sân đỏ, vợt và bóng pickleball trên sân xanh. Hàng dưới là vợt và quả cầu lông trên sân trong nhà, bóng chuyền xanh vàng trên sàn gỗ, rồi sân trống dưới đèn để dùng cho phần hướng dẫn đặt sân.
- **Ảnh cuộn** — Lưới 3×2 theo thứ tự tương ứng. Chụp cầu thủ bóng đá chuẩn bị sút, người chơi bóng rổ lên rổ, người chơi pickleball vươn đón bóng, người chơi cầu lông lao tới đỡ cầu và người chơi bóng chuyền bật nhảy cạnh lưới. Khung cuối là nhóm bạn bước vào sân đêm. Dùng ánh sáng bên, màu xanh sẫm và hổ phách, dáng người và dụng cụ đúng môn. Cả ba ảnh nguồn đều không có chữ, logo hoặc watermark.

<details>
<summary>Prompt ImageGen gốc · Hero</summary>

Use case: photorealistic-natural. Generate a single cinematic photographic website hero background, very wide landscape 16:9, for SportCourt court reservations in Vietnam. Take the attached user's reference as composition inspiration: multiple different sport courts sharing one scene, visible goal, basketball hoop and court nets. Reinterpret as real understated architectural sports photography. An elevated oblique wide angle view of a believable modern outdoor sports complex at dusk after a brief rain, with green five-a-side soccer pitch, rust-orange and subdued teal hard courts, lit basketball hoop and a net with accurate painted lines. The main courts and bright points of interest sit in the right two thirds, skyline/trees and two warm floodlights along the upper right, dark left third and dark upper left as deliberate negative space for a website headline, real amber lights raking across textured pavement, deep green-black shadows and gentle blue-hour atmosphere, natural volumetric light with fine rain haze, quiet after hours. The closest lower right court has material detail and is visually prominent. Restrained 35mm cinema film color grading, believable geometry, candid photography, a premium contemporary sports campaign. No text, signage, typography, labels, graphic light trails, icons, logo, watermark, collage or UI. Edge to edge photograph.

</details>

<details>
<summary>Prompt ImageGen gốc · Ảnh quảng bá</summary>

Use case: photorealistic-natural. For a SportCourt cinematic editorial web gallery, generate ONE edge-to-edge landscape image containing a precise contact sheet of 3 columns by 2 rows (six equal panels, flush hard boundaries at one-third and two-thirds width, exactly halfway height; NO gaps, gutters, borders, blending or typography). Each panel must be a fully independent 4:3 horizontal photographic composition, cropped with the subject centered, as the result will be sliced into six files. Top left: football with a worn white and black soccer ball and goal, on dark emerald five-a-side turf at night from field level, mist and floodlights. Top middle: overhead view of a burnt-orange basketball on a dark brick-red and blue-gray outdoor court close to a sweeping crisp white arc, long shadow and evening light. Top right: orange pickleball and two matte paddles on a teal court with low mesh net, low oblique angle and amber sunlight. Bottom left: white feather badminton shuttlecock and a dark racket in sharp focus on a green indoor badminton court, out-of-focus net and high side windows. Bottom middle: yellow-blue volleyball in foreground on an amber hardwood indoor volleyball court with taut high net, dark bleachers, sidelighting. Bottom right: wide view of an empty court under floodlights, dark deep forest green and bronze, diagonal ground lines and moody shadows, suitable for a web banner crop. Tactile materials, authentic court markings and equipment, subtle analog cinema grain, elevated premium sports magazine art direction, strong side lighting, natural lenses, no people, no writing anywhere, no watermark. Avoid visual elements crossing the cell boundaries. Generate the grid as wide and high-resolution as possible, ideally 2:1.

</details>

<details>
<summary>Prompt ImageGen gốc · Ảnh cuộn</summary>

Use case: photorealistic-natural. Cinematic SportCourt sports campaign motion photos, ONE landscape contact sheet with EXACT 3 columns by 2 rows, six equal edge-to-edge rectangles, strict vertical divisions at thirds and horizontal split at halfway, no gutters or graphics. The panels will be sliced into separate files. Subject centered in each panel. Top left: Vietnamese amateur footballer in cream jersey winding up for a strike at night, wet green artificial turf and goal, shot at grass height, subtle movement spray. Top middle: Vietnamese basketball player in a muted rust jersey leaping for a layup in an outdoor court, orange ball close to hoop, fading blue-hour sky and amber rim light. Top right: Vietnamese pickleball player reaching for a volley with a short matte paddle at a dark teal hard court, orange perforated ball, late sun, realistic short net. Bottom left: Vietnamese badminton player in an off-white shirt lunging and extending a slim stringed badminton racket under dramatic indoor sidelighting, a tiny white shuttlecock, green floor. Bottom middle: Vietnamese volleyball player in dark sports jersey jumping beside a high net toward a blue-yellow volleyball in a moody wooden indoor court, warm lights. Bottom right: wide cinematic night photograph of Vietnamese friends in sportswear stepping onto an illuminated local sports court from behind, open space and floodlights. Understated premium editorial sports photography, actual realistic anatomy and sports equipment, dark forest green and warm amber color grading, natural grain, uncluttered visual rhythm, no logos, watermarks, lettering, color overlays or borders. 2:1 aspect ratio if possible.

</details>
