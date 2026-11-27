**TRƯỜNG ĐẠI HỌC THỦY LỢI**

**KHOA CÔNG NGHỆ THÔNG TIN**

# **BÁO CÁO BÀI TẬP LỚN**

## **MÔN: THIẾT KẾ VÀ PHÁT TRIỂN GAME**

# **ĐỀ TÀI: DUNGEON EATER**

**Giáo viên hướng dẫn:** Trương Xuân Nam

**Lớp:** 65CNTT

Hà Nội, tháng 9 năm 2026

| STT | Mã sinh viên | Họ và tên | Vai trò / Nhiệm vụ |
| :---: | :---: | :---- | :---- |
| 1 | 2351060441 | Nguyễn Văn Hải | Trưởng nhóm |
| 2 | 2351060445 | Nguyễn Minh Hiệp | Thành viên |
| 3 | 2351060444 | Ngô Văn Hiến | Thành viên |
| 4 | 2351060443 | Trần Hữu Hậu | Thành viên |

# **PHẦN 1: HIGH CONCEPT & GIỚI THIỆU NHÓM**

## **1.1 High Concept**

* **Tên Game:** Dungeon Eater  
* **High concept:** Game roguelike chặt chém góc nhìn topdown, nhập vai đầu bếp săn tìm nguyên liệu quý hiếm trong dungeon, chế biến các món ăn độc đáo từ chúng để phục vụ thực khách và tái đầu tư lợi nhuận nhằm nâng cấp quán ăn lẫn trang bị chiến đấu.  
* **Hình ảnh minh họa:**


*Hình ảnh minh họa do AI vẽ*

## **1.2 Nhóm làm game: Nhóm DungeonEater**

| STT | Họ và tên | Vai trò / Nhiệm vụ |
| :---: | :---- | :---- |
| 1 | Nguyễn Văn Hải | Thảo luận ý tưởng game  Đóng góp ý tưởng vào High Concept,  Viết một phần Doc: phần 2, 1 Thiết kế tổng quan về game   |
| 2 | Nguyễn Minh Hiệp | Thảo luận ý tưởng game  Đóng góp ý tưởng vào High Concept,  Viết một phần Doc: phần 1 |
| 3 | Ngô Văn Hiến | Thảo luận ý tưởng game  Đóng góp ý tưởng vào High Concept,  |
| 4 | Trần Hữu Hậu | Thảo luận ý tưởng game,  Đóng góp ý tưởng vào High Concept,  |

# 

# **PHẦN 2: TỔNG QUAN VỀ GAME (GAME OVERVIEW)**

## **2.1 Thông tin chung**

* **Thể loại (Genre):** Action Roguelite / Hack & Slash,  Restaurant Management.   
* **Chủ đề (Theme):** Fantasy, Dungeon Explorer  
* **Yếu tố**:  
  * Game sẽ mang hơi hướng giả tưởng (fantasy), chỉ có hai loại chủng tộc: người và quái vật  
  * Con người tồn tại ngoài dungeon, quái vật tồn tại trong dungeon  
* **Phong cách đồ họa (Style):** Pixel Art  
* **Trình tự chơi (Sequence):** 2 pha nối tiếp nhau  
  * Roguelike: Chiến đấu trong dungeon  
  * Quản lý: nhà hàng, nấu ăn phục vụ thực khách  
  * Vòng lặp cốt lõi của game là: Săn quái → Thu nguyên liệu → Nấu món → Phục vụ → Nhận Gold/Reputation → Nâng cấp → Tiến sâu hơn.

## **2.2 Phân loại người chơi mục tiêu**

* Phân loại người chơi hướng tới: game thủ hardcore yêu thích lối chơi game roguelike, cày cuốc

## **2.3 Luồng chơi tổng thể (Game Flow)**

Bắt đầu game, người chơi được nhập vai vào nhân vật chính vô danh, tỉnh dậy trong dungeon với kiếm và cung sẵn trên người, nhân vật chính không biết minh là ai, vừa đói vừa khát. Đây sẽ là giai đoạn hướng dẫn về cơ chế combat, dungeon của game (pha chiến đấu \- dungeon), trong quá trình này, nhân vật chính sẽ nhận ra món ăn nấu từ nguyên liệu rơi ra từ quái rất ngon

Sau khi hoàn thành hướng dẫn combat đầu game, nhân vật chính sẽ đi ra ngoài dungeon, bước chân ra thế giới bên ngoài. Ngay gần dungeon là một ngôi làng hẻo lánh, nghèo nàn, không có nhiều liên hệ với thế giới bên ngoài. Lúc này ta sẽ đến gặp người trong làng, mang những món nguyên liệu ta đã nhặt được trong dungeon ra bán, không ai đủ tiền để mua số hàng đó của nhân vật chính. Sau đó, trưởng làng sẽ đến gặp nhân vật chính và ngỏ ý đổi một căn nhà hoang trong làng lấy số nguyên liệu nhân vật chính nhặt được từ dungeon

Người chơi sẽ đồng ý dẫn đến mở ra pha kinh doanh (nhà hàng). Qua đó, vòng lặp đánh dungeon \-\> kinh doanh nhà hàng ăn \-\> nâng cấp chính thức bắt đầu 

Luồng game tổng quát  

## **2.4 Phong cách Trải nghiệm (Look & Feel)**

* **Visuals:**   
  * Tông màu chủ đạo: tươi sáng khi ở ngoài dungeon (màu xanh lá cây), u tối khi tiến vào dungeon (màu tím), cổ điển khi ở trong nhà hàng (màu nâu gỗ)  
  * Hiệu ứng đồ họa: Hiệu ứng đòn đánh trong combat, cho người chơi cảm giác lực mỗi khi ra đòn  
* **Audio:**   
  * Nhạc nền nhẹ nhàng, nhỏ giúp người chơi tập trung vào game  
  * Hiệu ứng âm thanh  
    * Hiệu ứng ân thanh khi đánh trúng đích, khi nhận sát thương: nặng nề, tạo cảm giác lực  
    * Hiệu ứng âm thanh khi nấu ăn, phục vụ khách, nâng cấp đồ: vui tươi, mang cảm giác thành tựu

## **2.5 Các khía cạnh tác động đến người chơi**

* **Chiến thuật / Chiến lược:** Tính toán khi giao chiến về lượng máu, số lượng định, số chiến lợi phẩm đã thu gom được, nếu người chơi chết, những có tỷ lệ đồ bị mất  
* **Cảm xúc / Tinh thần:**   
  * Cảm giác kịch tính khi sinh tồn và thỏa mãn khi chinh phục dungeon.  
  * Cảm giác thư thái khi nấu ăn phục vụ khách trong nhà hàng

## **2.6 Mục tiêu trải nghiệm & Lồng ghép màn chơi**

### **2.6.1. Mục tiêu trải nghiệm:**

Tạo trải nghiệm “hunter-chef”: người chơi vừa có cảm giác mạnh mẽ khi săn quái, vừa có cảm giác tính toán khi biến chiến lợi phẩm thành món ăn và phát triển nhà hàng. Game hướng tới cảm giác tò mò, thỏa mãn khi hạ elite/boss, bận rộn nhưng vui khi phục vụ và rõ ràng về tiến bộ sau mỗi vòng chơi.

**2.6.2. Trải nghiệm được lồng vào game:**

| Khoảnh khắc | Cảm xúc mục tiêu | Cách thể hiện |
| :---- | :---- | :---- |
| Bước vào dungeon | Tò mò \+ căng thẳng | Ánh sáng lạnh, ambience tối, âm thanh xa, room chưa lộ toàn bộ. |
| Hạ elite/boss | Bùng nổ \+ thỏa mãn | Hit-stop ngắn, drop hiếm, VFX loot nổi bật. |
| Chuẩn bị menu | Tính toán nhẹ | Công thức rõ, hiển thị lợi nhuận dự kiến |
| Giờ phục vụ | Bận rộn nhưng vui | Order icon, timer dễ đọc, phản ứng của khách rõ. |
| Mua nâng cấp | Cảm giác tiến bộ | So sánh before/after về damage, capacity, patience. |

# **PHẦN 3: GAMEPLAY & MECHANICS**

## **3.1 Gameplay (Cách chơi)**

Gameplay trong game đi theo vòng lặp:

* **Pha 1: chiến đấu (dungeon)**  
  * Hunt: di chuyển, tấn công, né trong dungeon để nhận nguyên liệu rơi ra từ quái và boss  
  * Rương báu: chứa công thức nấu ăn  
  * Loot: lựa chọn vật phẩm cần nhặt dựa trên giới hạn balo.  
* **Pha 2: nhà hàng**  
  * Cook: chọn công thức dựa trên tồn kho và giá bán, sau đó craft món ăn.  
  * Serve: giao món theo order đến bàn và thời gian patience.  
* **Pha trung gian:**  
  * Upgrade: dùng Gold và vật liệu để nâng vũ khí, balo, nội thất nhà hàng.  
  * Run tiếp theo: quay lại dungeon với sức mạnh/hiệu quả tốt hơn.  
* **Cơ chế chuyển pha:** Mô phỏng một ngày  
  * Giai đoạn 1 (Quãng nghỉ): Bắt đầu một ngày, trời sáng, người chơi xuất hiện trong phòng ngủ của nhà hàng. Người chơi có thể tương tác với npc quanh làng, mua đồ từ trưởng làng, nâng cấp nội thất nhà hàng, trang bị.  
  * Giai đoạn 2 (Pha chiến đấu): Người chơi tiến vào dungeon sẽ chuyển sang giai đoạn 2 ngay lập tức. Nếu người chơi thoát ra khỏi dungeon ngay lập tức \-\> buổi chiều \-\> sang giai đoạn 3\. Nếu người chơi tiếp tục thám hiểm dungeon và sống sót trở ra \-\> buổi chiều \-\> sang giai đoạn 3\. Nếu người chơi chết trong lúc thám hiểm dungeon \-\> tỉnh dậy ở cửa dungeon \-\> buổi chiều \-\> sang giai đoạn 3  
  * Giai đoạn 3 (Quãng nghỉ):  Người chơi có thể tương tác với npc quanh làng, mua đồ từ trưởng làng, nâng cấp nội thất nhà hàng, trang bị. Nếu người chơi trở về nhà hàng và tương tác với quầy thanh toán \-\> sang giai đoạn 4  
  * Giai đoạn 4 (Pha nhà hàng): người chơi nấu ăn và phục phụ cho đến khi hết khách hoặc hết thời gian tối đa là 10 phút \-\> sang giai đoạn 5  
  * Giai đoạn 5 (Quãng nghỉ): Trời tối, người chơi có thể tương tác với npc quanh làng, mua đồ từ trưởng làng, nâng cấp nội thất nhà hàng, trang bị. Nếu người chơi tương tác với chiếc giường trong phòng ngủ của nhà hàng \-\> lưu game \-\> sang giai đoạn 1

Qua các vòng lặp, một số hint về câu chuyện có thể sẽ được bật mí theo: 

* Tỉ lệ: số vòng lặp càng nhiều \-\> tỷ lệ xuất hiện hint càng lớn, ví dụ có khả năng có vị khách sau khi ăn xong sẽ bắt chuyện và trả lời một số bí ẩn về ngôi làng hay về dungeon, về thế giới \- lore game  
* Thỏa mãn một số điểu kiện để mở hint, ví dụ như làm các nhiệm vụ phụ 

## **3.2 Mechanics (Quy luật trong Game)**

### **3.2.1. Hệ thống Combat:**

* Điều khiển:   
  * WASD di chuyển 8 hướng;  
  *  LMB/J Light Attack; RMB/K Heavy hoặc Charged Attack;  
  * Space Dash;  
  * Q đổi vũ khí  
  * R dùng item  
  * E Weapon Skill;  
  * F Interact/Pickup  
  * Tab chuyển quick item  
  * I hành trang (inventory)  
  * M mở map  
  * Esc Pause.  
* Máu (HP): Player có HP cố định 100   
* Phòng thủ: Dash là công cụ phòng thủ chính, có i-frame ngắn.  
* Thể lực: Player có thể lực cố định 100, Dash mất thể lực 20, Tự hồi phục với tốc độ $10\ điểm/giây$ sau $0.5$ giây không tiêu tốn thể lực.   
* Phản hồi va chạm: Hit feedback gồm flash/tint, hit sound, knockback nhẹ hoặc hit-stop 40–80 ms cho heavy hit.

**Hệ thống Vũ khí:** Cho phép thay đổi linh hoạt qua lại giữa combat.

* Item: Máu: hồi 20 máu mỗi lần uống, mỗi lần uống mất 1 lọ, mua từ trưởng làng

| Vũ khí | Vai trò | Light | Heavy | Skill | Trade-off |
| :---- | :---- | :---- | :---- | :---- | :---- |
| Kiếm | Cận chiến, an toàn vừa | Combo 3 hit | Cleave hình cung | Whirlwind / Spin Slash | DPS ổn nhưng phải áp sát. |
| Cung | Tầm xa, kiểm soát vị trí | Quick Shot | Charged Shot | Piercing Arrow | An toàn hơn nhưng dễ hụt và cần aim. |

#### Hệ thống Quái vật:

* Crep: 3 loại tầm xa, cận chiến, đột kích rải khắp dungeon.  
* Boss: Xuất hiện ở cuối dungeon với lượng HP và bộ kỹ năng đặc biệt.

#### Hệ thống Inventory:

* Common Ingredients, Elite Material và Boss Material được thu thập trong dungeon, mất 50% khi chết trong dungeon.  
* Balo có giới hạn slot; người chơi phải bỏ hoặc ưu tiên loot khi đầy.  
* Inventory mặc định có 10 ô hành trang, mỗi item chứa được 5 stacks khi bắt đầu game, \+5 ô mỗi khi hạ một boss (qua 1 màn dungeon)  
* Inventory có hàng quick item, vĩnh viễn chỉ có 4 ô, kéo thả item từ ô hành trang xuống ô quick item để xác lập quick item, RMB (chuột phải) để tháo quick item đã xác lập, quick item đã xác lập vẫn tồn tại trong ô hành trang  
* Không thể mở inventory khi đang bị quái target

#### Map:

* Nhấn M để mở map  
* Không thể mở map khi đang bị quái target

### **3.2.2. Hệ thống Restaurant:**

* Nội thất bao gồm:  
  * Quầy bếp  
  * Quầy thanh toán  
  * 6 bộ bàn ghế, mỗi bộ gồm 1 bàn  
  * Tủ đồ  
  * Lỏ rèn  
  * Lò nướng  
  * Giường ngủ  
* Món ăn có 3 nấc: Hoàn hảo, tốt, tệ  
* Công thức (recipe) gồm tên món, danh sách nguyên liệu \+ số lượng, giá bán  
* Chọn recipe đã mở và đủ nguyên liệu.  
* Chọn số lượng và xem trước nguyên liệu tiêu hao cùng doanh thu dự kiến.  
* Tạo món ăn ngay thông qua lò nướng, mini game căn thời gian, bấm chuẩn để có món ăn tốt nhất  
* Ca phục vụ kéo dài 10 phút, tối đa 20 khách; khách có order icon và patience timer.  
* Cơ chế reputation: tất cả mọi khách ban đầu có mặc định 20 điểm reputation

| NPC | Reputation | Tiền công |
| :---- | :---- | :---- |
| Dân làng | Ngồi chờ bàn: \-0.2 điểm/s Ngồi chờ món: \-0.2 điểm/s Món ăn: hoàn hảo \+3, tốt \+0, tệ \-3 | reputation\>= 15 là 100% giá món 15 \>  reputation \> 7 là 50% giá món 7 \>= reputation \> 0 là 25% giá món repution \= 0 là 0% giá món Thương nhân sẽ trả giá gấp x1.5 lần dân làng |
| Thương nhân | Ngồi chờ bàn: \-0.5 điểm/s Ngồi chờ món: \-0.5 điểm/s Món ăn: hoàn hảo \+5, tốt \+0, tệ \-5 |  |

#### Hệ thống Economy:

* Gold nhận từ bán món và không mất khi chết trong dungeon.  
* Reputation nhận từ kết quả phục vụ và không mất khi chết.


## **3.3 Tùy chọn Game (Game Options)**

Tùy chọn Lối chơi & Hiển thị (Gameplay & Accessibility Options):

* Hiển thị lượng sát thương (Damage Numbers): Bật/Tắt các con số nhảy trên đầu quái khi đánh trúng. Hỗ trợ người chơi nắm rõ lượng dame xuất ra để canh đòn kết liễu.  
* Độ rung màn hình (Screen Shake): Điều chỉnh từ 0% \- 100%. Giúp người chơi dễ say xe tắt bớt chấn động, trong khi giữ nguyên tín hiệu âm thanh cảnh báo khi bị trúng đòn nặng.  
* Hỗ trợ ngắm bắn cung (Aim Assist): Bật/Tắt chế độ tự động căn góc lệch tối đa $\pm 1{0}^{\circ }$ về phía quái vật gần nhất cho người chơi thao tác bằng bàn phím.

Tùy chọn Âm thanh (Audio Settings):

* Cho phép chỉnh độc lập 3 kênh âm lượng: Master (Tổng), BGM (Nhạc nền), và SFX (Hiệu ứng). Giúp người chơi tăng âm lượng SFX để lắng nghe âm thanh tụ chiêu (telegraph sound cue) của quái trong các tầng ngục tối.

Tùy chọn Điều khiển (Keybindings):

* Tự do thay đổi các phím nóng điều khiển phù hợp với thói quen của từng game thủ (ví dụ: chuyển từ cụm phím J/K sang các nút phụ trên chuột).

## **3.4 Giới hạn & Rào cản (Constraints)**

Rào cản Sức chứa Balo (Inventory Capacity Constraint):

* Khởi điểm chỉ có 10 ô chứa đồ và giới hạn stack 5 item. Người chơi bắt buộc phải đứng trước bài toán lựa chọn: vứt bớt thịt thường giá rẻ để nhường chỗ cho nguyên liệu quý của Boss hoặc công thức nấu ăn mới.

Khóa Phòng Giao Tranh (Dungeon Arena Lock):

* Ngay khi người chơi bước chân vào phòng quái trong Dungeon, các lối ra vào sẽ tự động hạ cửa đá phong tỏa. Cửa chỉ mở khi toàn bộ quái trong phòng bị tiêu diệt. Quy tắc này ngăn chặn triệt để hành vi chạy né quái để "lùa" đồ mà không tham gia chiến đấu.

Cấm Mở Menu khi Đang Bị Quái Nhắm Đến (Combat State Restriction):

* Không thể mở Balo hoặc xem Bản đồ toàn cảnh khi đang bị quái vật target. Rào cản này buộc người chơi phải sắp xếp sẵn các bình máu và trang bị cần thiết vào thanh Quick Item trước khi bước vào giao tranh.

Giới hạn Khách & Thời gian Ca Mở Quán (Restaurant Shift Limit):

* Một ca phục vụ tối đa chỉ nhận 20 lượt khách hoặc kết thúc sau 10 phút. Ngăn người chơi cày tiền vô hạn trong một ngày ảo, buộc người chơi phải quay lại Dungeon để săn thêm nguyên liệu cho ngày tiếp theo.

Rào cản Tiến trình Mở Khóa Màn (Progression Gate):

* Để mở cánh cổng bước sang Tầng ngục kế tiếp, người chơi không chỉ cần hạ gục Boss tầng hiện tại mà còn phải nâng cấp Nhà hàng đạt cấp độ yêu cầu. Điều này ràng buộc người chơi phải trải nghiệm song song cả hai khía cạnh hành động và quản lý đúng như High Concept đề ra.

Lưu game thông qua ngủ, không có quicksave để đảm bảo trải nghiệm chuẩn rouguelike trong dungeon và quản lý nhà hàng trong restaurant

# **PHẦN 4: STORY, SETTING & CHARACTERS**

## **4.1 Cốt truyện (Story)**

### 4.1.1. Lore game

Ngôi làng Londo từng là một ngôi làng xinh đẹp, bao quanh bởi khu rừng và các ngọn núi cao, muốn từ làng tiến ra thế giới bên ngoài cực kì khó khăn do địa hình hiểm trở, do đó, việc liên hệ giữa làng với thế giới bên ngoài là vô cùng hạn chế, chỉ thỉnh thoảng có một vài thương nhân lui đến tìm kiếm các cơ hội làm ăn

Một ngày nọ, trong khu rừng gần làng xuất hiện một dungeon, âm khí từ dugeon tràn ra và bao phủ khắp làng khiến sản vật của ngôi làng dần thối nát, cánh đồng và các cây lương thực chết khô. Ngôi làng trước giờ mang màu sắc rực rỡ của cây trái nay bị thay thế bằng một màu xanh, nhưng màu xanh đó không tượng trưng cho sự no đủ mà là màu xanh của cây cỏ dại. Do ám khí từ dungeon, các loại cây dại phát triển mạnh mẽ, chúng tiêu diệt các các cánh đồng của làng, biến Londo từ một ngôi làng tràn đầy sức sống trở nên xơ xác, nghèo đói

### 4.1.2. Cốt chuyện game

Sau một thời gian, nhân vật chính xuất hiện từ trong lòng dungeon, định cư tại ngôi làng và mở một nhà hàng ăn. Nhân vật chính dùng món ăn nấu từ những nguyên liệu của dungeon để cứu rỗi dân làng, các thương nhân từ thế giới bên ngoài cũng tìm đến

Nhân vật chính không biết mình là ai, qua cuộc sống ở làng và các cuộc thám hiểm vào dungeon, nhân vật chính nhận ra bản thân là tạo vật được vị thần tồn tại ở đáy của dungeon tạo ra, hắn tên Gwyn. Nhân vật chính nhận ra bản thân được tạo thành từ nguồn sống của ngôi làng, chính là căn nguyên dẫn ngôi làng đến cảng nghèo đói, xơ xác và ám khí từ dungeon chính là chiếc vòi hút sinh khí để Gwyn tạo ra anh

Nhân vật chính đứng trước hai lựa chọn. Thứ nhất, chọn tiêu diệt vĩnh viễn Gwyn trong trận chiến cuối cùng, nhân vật chính và dungeon cũng chết theo, trò chơi kết thúc. Thứ hai, chọn phong ấn vị thần Gwyn, nhân việt chính và dungeon vẫn sẽ tồn lại, nhân vật chính tiếp tục vận hành quán ăn, tiếp tục lừa dân làng tin rằng “Bạn chính là vị cứu tinh”

## **4.2 Bối cảnh**

Hai bản đồ:

* Bản đồ 1: Ngôi làng gồm có quán ăn của nhân vật chính, nhà dân, dân làng, người chơi vận hành quán ăn để thu tiền, mức độ hài lòng của khách và nâng đồ, nội thất  
* Bản đồ 2: Dungeon gồm các tầng dungeon để người chơi thám hiểm, càng tiến xâu, người chơi càng thu được nhiều nguyên liệu ngon và tìm hiểu về lore game

## **4.3 Nhân vật (Characters)**

* **Nhân vật chính:** Nhân vật người chơi nhập vai  
* **Dân làng (NPC làng):**   
  * Trưởng làng Godwin: lão già  
  * Gia đình 1: chồng Sam, vợ Nana, con gái Leaf  
  * Gia đình 2: chồng Gam, vợ Ana, con trai Vincent  
  * Gia đình 3: chồng Dam, vợ Sana, con gái Vini  
* **Khách (NPC khách):** Các thương nhân từ thế giới bên ngoài  
* **Kẻ địch:**  
  * Nấm, tấn công tầm xa, dùng bào tử để tấn công  
  * Slime, các cục nhầy nhụa nhiều màu sắc, tấn công bằng cách lao đến đối thủ  
  * Bọ: dùng chân để tấn công  
* **Boss:**  
  * Tầng 1: con rắn khổng lồ  
  * Tầng 2: con lợn rừng khổng lồ  
  * Tầng 3: người đá khổng lồ  
  * Tầng 4: dual boss, 2 hiệp sĩ  
  * Tầng 5: Gwyn, thần sáng tạo

# **PHẦN 5: THIẾT KẾ MÀN CHƠI (LEVEL DESIGN)**

## **5.1. Pha kinh doanh (nhà hàng)**

Màn chơi nhà hàng: 

* Tóm tắt: màn chơi ở chế độ dễ, tạo cảm giác dễ chơi để người chơi chill sau khi tập trung chiến đấu ở dungeon  
* Điều kiện yêu cầu: không có điều kiện yêu cầu cho màn này   
* Chi tiết có thể xảy ra:   
  * Khách là dân làng sẽ đến quán  
  * Khách là thương nhân sẽ đến quán  
  * Khách cho manh mối về lore game (có thể là thương nhân hoặc dân làng)  
* Phần thưởng khi qua màn: Điểm reputation, tiền vàng, manh mối về cốt truyện game  
* Trải nghiệm của người chơi khi qua màn:   
* Động lực để qua màn sau: Phục vụ khách càng tốt thì vàng và điểm raputation nhận được càng nhiều  
* Mini game nấu ăn: Khi nhấn nút nấu, màn hình hiện ra một thanh đo (gồm vùng perfect, good,worst) và cây kim di chuyển. Căn nhấn đúng vị trí để hoàn thành món ăn với chất lượng tốt nhất  
* Map: Nhà hàng  

## **5.2. Pha chiến đấu (dungeon)**

Màn chơi tầng 1 dungeon:

* Tóm tắt: màn chơi ở chế độ dễ, tạo cảm giác dễ chơi để người chơi bắt đầu. Kích thích sự hứng thú, khám phá của người chơi. Người chơi được trải nghiệm nhân vật trong game, khung cảnh, âm thanh, hình ảnh trong game. Màn chơi với độ khó không cao giúp người chơi dễ dàng vượt qua tạo cảm giác chiến thắng, từ đó đưa người chơi đến với những màn chơi khó hơn.   
* Điều kiện yêu cầu: không có điều kiện yêu cầu cho màn này   
* Chi tiết có thể xảy ra:   
  * Sau khi hạ quái vật có thể rơi ra vật phẩm,   
  * Bị quái vật tấn công thì nhân vật sẽ mất máu,   
  * Bị nhân vật tấn công thì quái sẽ mất máu,   
  * Nhân vật đạp bẫy thì mất máu  
  * Khi máu của nhân vật về mức 0 thì nhân vật sẽ chết,   
  * Khi máu của quái vật về mức 0 thì quái vật sẽ chết,   
  * Cách qua màn: đánh bại boss rắn khổng lồ  
* Trải nghiệm trong màn:  
  * Player đi qua các phòng để clear quái \-\> phòng key hoặc phòng rương báu sẽ mở  
  * Một số phòng rương báu sẽ có thể mở tùy ý  
  * Mở toàn bộ key sẽ mở phòng boss (Key là các trái tim màu đen)  
* Phần thưởng khi qua màn: Nguyên liệu hiếm để nấu ăn, nâng cấp trang bị, nội thất nhà hàng và vàng để nâng cấp trang bị, nội thất nhà hàng  
* Trải nghiệm của người chơi khi qua màn: người chơi được trải nghiệm cảm giác nhập vai và chiến đấu với quái vật, bước đầu tạo cảm giác nhập vai, dẫn dắt người chơi đến với những quái vật khó hơn phía sau.   
* Động lực để qua màn sau: tạo sự kích thích từ hình ảnh và âm thanh, tạo sự ham muốn tiến đến những màn khó hơn phía sau. Nhận những phần thưởng để có thể chiến đấu với những quái vật phía sau   
* Map: Ngục tối  
  * Vùng bẫy gai màu đen trên sàn  
  * Bố trí quái  
  * Vị trí rương báu (nằm trong các căn phòng nhỏ)  
  * Vị trí key mở cửa (nằm trong các căn phòng nhỏ)


Màn chơi tầng 2 dungeon:

* Tóm tắt: đầm lầy độc khiến người chơi mất máu mỗi 2s, di chuyển chậm hơn, quái đông hơn và máu trâu hơn x1.5 lần  
* Điều kiện yêu cầu: qua màn 1  
* Chi tiết có thể xảy ra:   
  * Sau khi hạ quái vật có thể rơi ra vật phẩm,   
  * Bị quái vật tấn công thì nhân vật sẽ mất máu,   
  * Bị nhân vật tấn công thì quái sẽ mất máu,   
  * Nhân vật đạp bẫy thì mất máu  
  * Nhân vật đạp phải vũng đầm lầy độc trên sàn mất máu mỗi 2s, làm chậm x2 lần  
  * Khi máu của nhân vật về mức 0 thì nhân vật sẽ chết,   
  * Khi máu của quái vật về mức 0 thì quái vật sẽ chết,   
  * Cách qua màn: đánh bại boss lợn rừng khổng lồ  
* Trải nghiệm trong màn:  
  * Player đi qua các phòng để clear quái \-\> key sẽ mở  
  * Một số phòng rương báu sẽ có thể mở tùy ý  
  * Mở toàn bộ key sẽ mở phòng boss (Key là các trái tim màu đen)  
* Phần thưởng khi qua màn: Nguyên liệu hiếm để nấu ăn, nâng cấp trang bị, nội thất nhà hàng và vàng để nâng cấp trang bị, nội thất nhà hàng  
* Trải nghiệm của người chơi khi qua màn: khó, thử thách  
* Động lực để qua màn sau: cảm giác sung sướng khi qua màn  
* Map: Đầm lầy độc  
  * Độc màu xanh đậm trên sàn nhà  
  * Bẫy gai màu đen  
  * Bố trí quái và vật cản  
  * Vị trí rương báu (nằm trong các căn phòng nhỏ)  
  * Vị trí key mở cửa (nằm trong các căn phòng đánh quái)

 

Màn chơi tầng 3 dungeon:

* Tóm tắt: băng giá làm tốc độ ra đòn giảm x2 lần, quái đông hơn và máu trâu hơn x1.5 lần  
* Điều kiện yêu cầu: qua màn 2   
* Chi tiết có thể xảy ra:   
  * Sau khi hạ quái vật có thể rơi ra vật phẩm,   
  * Bị quái vật tấn công thì nhân vật sẽ mất máu,   
  * Bị nhân vật tấn công thì quái sẽ mất máu,   
  * Nhân vật đạp bẫy thì mất máu  
  * Tốc độ đánh giảm x2 lần  
  * Khi máu của nhân vật về mức 0 thì nhân vật sẽ chết,   
  * Khi máu của quái vật về mức 0 thì quái vật sẽ chết,   
  * Cách qua màn: đánh bại boss người đá khổng lồ  
* Trải nghiệm trong màn:  
  * Player đi qua các phòng để clear quái \-\> phòng key sẽ mở  
  * Các key (tim đen) đóng vai trò là cổng dịch chuyển đến thẳng phòng boss, vừa là key để giảm độ khó boss  
  * Mở toàn bộ key sẽ giảm độ khó của boss (tốc độ đánh sẽ trở lại x1)  
* Phần thưởng khi qua màn: Nguyên liệu hiếm để nấu ăn, nâng cấp trang bị, nội thất nhà hàng và vàng để nâng cấp trang bị, nội thất nhà hàng  
* Trải nghiệm của người chơi khi qua màn: khó, thử thách  
* Động lực để qua màn sau: cảm giác sung sướng khi qua màn  
* Map: Băng tuyết  
  * Bẫy gai màu đen  
  * Bố trí quái và vật cản  
  * Vị trí key mở cửa

 
Màn chơi tầng 4 dungeon:

* Tóm tắt: Cột lửa thiêu đốt máu của người chơi mỗi lần dính phải, quái đông hơn và máu trâu hơn x1.5 lần  
* Điều kiện yêu cầu: qua màn 3  
* Chi tiết có thể xảy ra:   
  * Sau khi hạ quái vật có thể rơi ra vật phẩm,   
  * Bị quái vật tấn công thì nhân vật sẽ mất máu,   
  * Bị nhân vật tấn công thì quái sẽ mất máu,   
  * Nhân vật đạp bẫy thì mất máu  
  * Cột lửa phun từ nền nhà làm người chơi mất máu nếu chạm vào  
  * Khi máu của nhân vật về mức 0 thì nhân vật sẽ chết,   
  * Khi máu của quái vật về mức 0 thì quái vật sẽ chết,   
  * Cách qua màn: đánh bại boss hai hiệp sĩ  
* Trải nghiệm trong màn:  
  * Player đi qua các phòng để clear quái \-\> phòng key sẽ mở (ngoại trừ 1 phòng key trêm cùng map có thể mở tùy ý)  
  * Một số phòng rương báu sẽ có thể mở tùy ý  
  * Mở toàn bộ key sẽ giảm độ khó của boss (loại bỏ dung nham trong phòng boss)   
  * Có thể đi thẳng vào phòng boss  
* Phần thưởng khi qua màn: Nguyên liệu hiếm để nấu ăn, nâng cấp trang bị, nội thất nhà hàng và vàng để nâng cấp trang bị, nội thất nhà hàng  
* Trải nghiệm của người chơi khi qua màn: khó, thử thách  
* Động lực để qua màn sau: cảm giác sung sướng khi qua màn  
* Map: Lửa  
  * Dung nham đỏ trên sàn  
  * Bẫy gai màu đen  
  * Bố trí quái và vật cản  
  * Vị trí rương báu  
  * Không có bất kỳ key nào, có thể mở cửa phòng boss đánh luôn  
  * Vị trí đài phun nước dập lửa


Màn chơi tầng 5 dungeon:

* Tóm tắt: quái rất mạnh, ăn 1 chiêu là nằm, quái đông hơn và máu trâu hơn x1.5 lần  
* Điều kiện yêu cầu: qua màn 4  
* Chi tiết có thể xảy ra:   
  * Sau khi hạ quái vật có thể rơi ra vật phẩm,   
  * Bị quái vật tấn công thì nhân vật sẽ mất máu,   
  * Bị nhân vật tấn công thì quái sẽ mất máu,   
  * Khi máu của nhân vật về mức 0 thì nhân vật sẽ chết,   
  * Khi máu của quái vật về mức 0 thì quái vật sẽ chết,   
  * Cách qua màn: đánh bại boss Gwyn  
* Phần thưởng khi qua màn: Nguyên liệu hiếm để nấu ăn, nâng cấp trang bị, nội thất nhà hàng và vàng để nâng cấp trang bị, nội thất nhà hàng hoặc kết thúc game  
* Trải nghiệm của người chơi khi qua màn: khó, thử thách  
* Động lực để qua màn sau: cảm giác sung sướng khi qua màn  
* Map: Ngục tối  
  * Không có vật cản, tiến lên và kết thúc game



## **5.3. Village**

* Tóm tắt: Ngôi làng, bối cảnh chính của game  
* Điều kiện yêu cầu: không có  
* Chi tiết có thể xảy ra:   
  * Nói chuyện với dân làng  
  * Mua đồ của trưởng làng  
* Động lực để qua màn sau: làng quê thư giãn  
* Map: village



# **PHẦN 6: GIAO DIỆN & ÂM THANH (UI/UX & AUDIO)**

## **6.1 Giao diện người dùng (UI)**

* **Màn hình HUD:** Thanh HP/MP, bản đồ nhỏ, danh sách phím tắt, chỉ số.  
* **Hệ thống Menu:** Menu chính, Pause Menu, Inventory, Game Over.  
* **Chế độ Camera:** Top-down / Third-person...

## **6.2 Hệ thống Điều khiển (Control System)**

Phím bấm (Bàn phím \+ Chuột / Tay cầm). Bảng tra cứu phím nóng.

## **6.3 Âm thanh (Audio)**

Bảng tổng hợp nhạc nền (BGM) và hiệu ứng âm thanh (SFX).

## **6.4 Hệ thống Trợ giúp (Tutorial & Help)**

Hướng dẫn tân thủ và các mẹo trong game.

# **PHẦN 7: GAME MATRIX**

## **7.1. Bảng ma trận nguyên liệu**

| STT | Tên nguyên liệu | Tầng xuất hiện | Nguồn gốc / Kẻ địch rơi ra | Phân loại | Giới hạn xếp chồng (Stack) | Ghi chú & Công dụng |
| :---- | :---- | :---- | :---- | :---- | :---- | :---- |
| **1** | **Nấm hang phát quang** | Tầng 1 | Rơi từ Nấm | Thường | 10 | Tỏa sáng xanh dịu, vị ngọt giòn thanh đạm. |
| **2** | **Chất nhầy dẻo** | Tầng 1 | Rơi từ Slime thường | Thường | 10 | Dai, đàn hồi, dùng làm chất tạo đông cho món ăn. |
| **3** | **Mẩu xương vụn** | Tầng 1, 2 | Rơi từ Bọ | Thường | 10 | Đập dập ninh lấy tủy hầm xúp. |
| **4** | **Thịt nạc Rắn khổng lồ** | Tầng 1 | Rơi từ Boss Rắn | **Hiếm (Boss)** | 10 | Thớ thịt dày, chắc, thơm nồng. |
| **5** | **Thớ thịt khô** | Tầng 2, 4 | Rơi từ Bọ | Thường | 10 | Thịt sấy tự nhiên trong ngục tối, mằn mặn. |
| **6** | **Củ rêu lọc độc** | Tầng 2 | Rơi từ Slime | Thường | 10 | Rễ thảo mộc đầm lầy, trung hòa ám khí độc hại. |
| **7** | **Nạc vai heo rừng** | Tầng 2 | Rơi từ Boss Lợn Rừng | **Hiếm (Boss)** | 10 | Tỷ lệ mỡ nạc đan xen béo ngậy. |
| **8** | **Tinh thể tuyết vụn** | Tầng 3 | Rơi từ Nấm | Thường | 10 | Bụi băng vĩnh cửu, giữ nhiệt lạnh cực lâu. |
| **9** | **Dịch Slime đông lạnh** | Tầng 3 | Rơi từ Slime | Thường | 10 | Sền sệt, mát lạnh như kem tuyết. |
| **10** | **Tủy đá nguyên khối** | Tầng 3 | Rơi từ Boss Người Đá | **Hiếm (Boss)** | 10 | Khoáng thạch mềm như bơ nằm trong ngực quái đá. |
| **11** | **Hỏa thạch vụn** | Tầng 4 | Rơi từ Quái rực lửa Tầng 4 | Thường | 10 | Tỏa nhiệt lượng cao, dùng áp chảo tái món ăn. |
| **12** | **Trứng thiết giáp quái** | Tầng 4 | Rơi từ Boss Đôi Hiệp Sĩ | **Hiếm (Boss)** | 10 | Vỏ cứng ánh kim, lòng đỏ bùi béo. |
| **13** | **Hạt nhân Sinh Mệnh** | Tầng 5 | Rơi từ Boss Cuối Gwyn | **Huyền thoại** | 1 | Nguồn năng lượng tạo nên dungeon và ký ức nhân vật chính. |

## **7.2. Bảng ma trận món ăn**

| STT | Tên món ăn | Tầng mở khóa | Công thức nguyên liệu yêu cầu | Giá bán cơ bản (Gold) | Món thường / Món Boss |
| :---- | :---- | :---- | :---- | :---- | :---- |
| **1** | **Xúp Nấm Dạ Quang** | Tầng 1 | • 2× Nấm hang phát quang • 1× Mẩu xương vụn | **30** | Món thường |
| **2** | **Thạch Slime Mềm** | Tầng 1 | • 3× Chất nhầy dẻo | **45** | Món thường |
| **3** | **Thịt Nướng Độc Mãng Xà** | Tầng 1 | • 1× Thịt nạc Rắn khổng lồ • 2× Nấm hang phát quang | **130** | **Món Boss**  |
| **4** | **Thịt Xông Khói Tro Tàn** | Tầng 2 | • 2× Thớ thịt khô • 1× Mẩu xương vụn | **60** | Món thường |
| **5** | **Thịt Heo Rừng Hầm Đầm Lầy** | Tầng 2 | • 1× Nạc vai heo rừng • 2× Củ rêu lọc độc | **180** | **Món Boss**  |
| **6** | **Kem Đá Pha Lê Băng** | Tầng 3 | • 2× Tinh thể tuyết vụn • 2× Dịch Slime đông lạnh | **85** | Món thường |
| **7** | **Tủy Đá Hấp Rêu Cổ** | Tầng 3 | • 1× Tủy đá nguyên khối • 2× Tinh thể tuyết vụn | **240** | **Món Boss**  |
| **8** | **Thịt Tái Bốc Lửa** | Tầng 4 | • 2× Thớ thịt khô • 1× Hỏa thạch vụn | **120** | Món thường |
| **9** | **Bữa Tiệc Thiết Kỵ Hoàng Gia** | Tầng 4 | • 1× Trứng thiết giáp quái • 2× Hỏa thạch vụn | **350** | **Món Boss**  |
| **10** | **Canh Khởi Nguyên (Mỹ Vị Cuối)** | Tầng 5 | • 1× Hạt nhân Sinh Mệnh • 1× Thịt nạc Rắn khổng lồ • 1× Nạc vai heo rừng • 1× Tủy đá nguyên khối • 1× Trứng thiết giáp quái | **1000** | **Món Cuối**  |

## **7.3. Bảng ma trận quái thường(CREEPS BALANCE MATRIX)**

*Quy ước:*

* Quái thường chỉ có đúng 3 chủng loại: **Slime** (đột kích/nhảy vồ), **Bộ Xương Khô** (tầm xa/bắn cung), và **Thây Ma** (cận chiến/dùng kiếm).  
* Các đòn đánh chỉ trừ thẳng vào HP của người chơi, **hoàn toàn không có hiệu ứng** (không độc, không làm chậm, không choáng, không thiêu đốt).  
* Độ trâu (HP) và Sát thương (ATK) tăng tiến theo cấp số nhân qua từng tầng (x1.5 lần qua mỗi tầng ngục theo thiết kế màn chơi ở Phần 5).

| STT | Tên Quái vật | Tầng xuất hiện | Vai trò / Cách tấn công | Máu (HP) | Sát thương (ATK) | Tốc độ chạy | Tầm đánh & Tần suất ra đòn | Hành vi cơ bản |
| :---- | :---- | :---- | :---- | :---- | :---- | :---- | :---- | :---- |
| **1** | **Slime Nhầy**  | Tầng 1 | Đột kích | 40 | 8 | 2.5 u/s | Cận chiến (1.0s / đòn) | Nhảy chồm về phía trước gây sát thương khi vào cự ly 2 units. |
| **2** | **Nấm** | Tầng 1 | Tầm xa | 30 | 10 | 2.0 u/s | Bắn xa 8 units (1.5s / tên) | Giữ khoảng cách và bắn thẳng bào tử vào vị trí người chơi. |
| **3** | **BọCận Chiến**  | Tầng 1 | Cận chiến | 60 | 12 | 1.8 u/s | Cận chiến (1.2s / chém) | Áp sát và chém thẳng mặt người chơi. |
| **4** | **Slime Đầm Lầy** | Tầng 2 | Đột kích | 60 | 12 | 2.5 u/s | Cận chiến (1.0s / đòn) | Tăng 1.5x máu so với T1; nhảy chồm gây dame thuần. |
| **5** | **Nấm Đầm Lầy** | Tầng 2 | Tầm xa | 45 | 15 | 2.0 u/s | Bắn xa 8 units (1.5s / tên) | Bào tử  gây dame lớn hơn |
| **6** | **BọĐầm Lầy** | Tầng 2 | Cận chiến | 90 | 18 | 1.8 u/s | Cận chiến (1.2s / chém) | Máu trâu x1.5 lần, chém dame nặng tay hơn. |
| **7** | **Slime Băng Giá** | Tầng 3 | Đột kích | 90 | 18 | 2.5 u/s | Cận chiến (1.0s / đòn) | Nhảy chồm gây dame |
| **8** | **Nấm Xương Băng Giá** | Tầng 3 | Tầm xa | 70 | 22 | 2.0 u/s | Bắn xa 8 units (1.5s / tên) | Bắn bào tử gây dame thuần. |
| **9** | **Bọ Băng Giá** | Tầng 3 | Cận chiến | 135 | 26 | 1.8 u/s | Cận chiến (1.2s / chém) | Tăng chỉ số máu và lực chém. |
| **10** | **Slime Rực Lửa** | Tầng 4 | Đột kích | 135 | 26 | 2.5 u/s | Cận chiến (1.0s / đòn) | Đột kích gây dame lớn hơn |
| **11** | **Nấm Rực Lửa** | Tầng 4 | Tầm xa | 105 | 32 | 2.0 u/s | Bắn xa 8 units (1.5s / tên) | Bắn bào tử sát thương cao. |
| **12** | **Bọ Rực Lửa** | Tầng 4 | Cận chiến | 200 | 38 | 1.8 u/s | Cận chiến (1.2s / chém) | Cực trâu, chém đòn mạnh mẽ. |
| **13** | **Slime Cổ Đại** | Tầng 5 | Đột kích | 200 | 38 | 2.5 u/s | Cận chiến (1.0s / đòn) | Biến thể quái mạnh nhất tầng cuối. |
| **14** | **Nấm Cổ Đại** | Tầng 5 | Tầm xa | 160 | 45 | 2.0 u/s | Bắn xa 8 units (1.5s / tên) | Bắn bào tử uy lực cực mạnh. |
| **15** | **Bọ Cổ Đại** | Tầng 5 | Cận chiến | 300 | 55 | 1.8 u/s | Cận chiến (1.2s / chém) | Sát thương chém cực cao, ăn 2 nhát là mất gần hết máu. |

### 

## **7.4. Bảng ma trận boss (BOSS BALANCE MATRIX)**

*Quy ước:*

* Xuất hiện ở căn phòng cuối cùng của mỗi tầng ngục.  
* Sở hữu lượng HP vượt trội và các đòn đánh uy lực diện rộng (AoE), đòi hỏi người chơi dùng Dash né chiêu chuẩn xác qua báo hiệu (Telegraph).

| Tầng ngục | Tên Boss | Danh hiệu / Hình thái | Máu (HP) | Sát thương (ATK) | Tốc độ chạy | Chuỗi Kỹ năng Đòn đánh | Tỷ lệ Rơi Nguyên Liệu Boss |
| :---- | :---- | :---- | :---- | :---- | :---- | :---- | :---- |
| **Tầng 1**  | **Rắn Khổng Lồ**  | Chúa tể hang tối | **500** | **20 \- 25** | 3.2 u/s | • Quét đuôi 180° phạm vi 3 units (20 DMG). • Cắn bổ nhào về phía trước (25 DMG). | 100% rơi: 1× Thịt nạc Rắn khổng lồ |
| **Tầng 2**  | **Lợn Rừng Khổng Lồ**  | Bá chủ đầm lầy | **750** | **28 \- 35** | 4.5 u/s | • Lao húc thẳng đường dài (35 DMG). • Dậm chân chấn động mặt đất xung quanh (28 DMG). | 100% rơi: 1× Nạc vai heo rừng |
| **Tầng 3**  | **Người Đá Khổng Lồ**  | Hộ vệ băng nguyên | **1200** | **40 \- 50** | 1.6 u/s | • Nện 2 tay xuống đất tạo sóng lan tỏa (45 DMG). • Quét tay hình nón phía trước (40 DMG). | 100% rơi: 1× Tủy đá nguyên khối |
| **Tầng 4**  | **Đôi Hiệp Sĩ (Dual Boss)**  | Song kiếm cấm vệ | **Mỗi con 1000** *(Tổng: 2000\)* | **35 \- 45** | 3.8 u/s | • Hiệp sĩ Kiếm: Chém 3 nhát liên hoàn áp sát (35 DMG/hit). • Hiệp sĩ Giáo: Đâm thẳng tầm xa xuyên thấu (45 DMG). | 100% rơi: 1× Trứng thiết giáp quái |
| **Tầng 5**  | **Gwyn**  | Thần sáng tạo (Boss Cuối) | **3000** | **55 \- 75** | 3.5 u/s | • Bắn chùm đạn ma pháp toàn sàn (55 DMG). • Triệu hồi cột năng lượng dội từ trần nhà (75 DMG). • Chém sóng kiếm càn quét diện rộng (65 DMG). | 100% rơi: 1× Hạt nhân Sinh Mệnh |

## **7.5. Bảng ma trận trang bị**

*Quy ước:*

* Tối đa 4 cấp độ (Lv.1 đến Lv.4), mỗi lần nâng cấp thuần tăng chỉ số sát thương.  
* Mở khóa lần lượt sau khi hạ Boss Tầng 1, Boss Tầng 2 và Boss Tầng 3\.

| Tên Trang bị | Cấp độ | Chi phí nâng cấp | Sát thương đánh thường (Light Attack) | Sát thương đòn mạnh (Heavy Attack) | Sát thương Kỹ năng (Weapon Skill)/Hồi chiêu | Ghi chú điều kiện |
| :---- | :---- | :---- | :---- | :---- | :---- | :---- |
| **Kiếm**  | **Lv.1** *(Gốc)*  | 0 | 20 | 40  | 60/60s | Mặc định đầu game |
|  | **Lv.2** | • 150 Gold • 1× Thịt nạc Rắn khổng lồ • 3× Mẩu xương vụn | 30 | 55  | 85/60s | Hạ Boss Tầng 1 |
|  | **Lv.3** | • 450 Gold • 1× Nạc vai heo rừng • 4× Củ rêu lọc độc | 40 | 80  | 125/2p | Hạ Boss Tầng 2 |
|  | **Lv.4** *(Max)* | • 950 Gold • 1× Tủy đá nguyên khối • 5× Tinh thể tuyết vụn | 50 | 120  | 180/2p | Hạ Boss Tầng 3 |
| **Cung**  | **Lv.1** *(Gốc)*  | 0 | 5 |  | 45/60s | Mặc định đầu game |
|  | **Lv.2** | • 150 Gold • 1× Thịt nạc Rắn khổng lồ • 3× Nấm hang phát quang | 10 |  | 65/60s | Hạ Boss Tầng 1 |
|  | **Lv.3** | • 450 Gold • 1× Nạc vai heo rừng • 4× Củ rêu lọc độc | 15 |  | 100/2p | Hạ Boss Tầng 2 |
|  | **Lv.4** *(Max)* | • 950 Gold • 1× Tủy đá nguyên khối • 5× Tinh thể tuyết vụn | 20 |  | 150/2p | Hạ Boss Tầng 3 |

### 

## **7.6. Bảng ma trận nội thất**

*Quy ước:*

* Tối đa 3 cấp độ (Lv.1 đến Lv.3).  
* Chỉ số mặc định: Dân làng mất \$-0.2\\text{ điểm/s}\$, Thương nhân mất \$-0.5\\text{ điểm/s}\$ khi chờ đợi.  
* Cơ chế duy nhất: Giảm trừ điểm mất Reputation khi khách phải chờ bàn hoặc chờ món.

| STT | Nội thất nâng cấp | Cấp độ | Chi phí nâng cấp (Gold) | Hiệu ứng cơ chế (Giảm tốc độ trừ Reputation) | Điều kiện mở khóa |
| :---- | :---- | :---- | :---- | :---- | :---- |
| **1** | **Bàn ghế ăn**  | **Lv.1** *(Gốc)*  | 0 | Không giảm (mất nguyên bản \$-0.2\$ hoặc \$-0.5\\text{ điểm/s}\$) | Có sẵn 4 bộ ban đầu |
|  |  | **Lv.2** | 250 | Giảm **15%** tốc độ trừ Reputation khi khách ngồi chờ món | Vượt qua Tầng 1 Dungeon |
|  |  | **Lv.3** *(Max)* | 650 | Giảm **30%** tốc độ trừ Reputation khi khách ngồi chờ món | Vượt qua Tầng 3 Dungeon |
| **2** | **Lò nướng**  | **Lv.1** *(Gốc)*  | 0 | Không giảm (mất nguyên bản \$-0.2\$ hoặc \$-0.5\\text{ điểm/s}\$) | Có sẵn 1  |
|  |  | **Lv.2** | 200 | Giảm **15%** tốc độ trừ Reputation khi khách chờ bàn trống | Vượt qua Tầng 1 Dungeon |
|  |  | **Lv.3** *(Max)* | 550 | Giảm **30%** tốc độ trừ Reputation khi khách chờ bàn trống | Vượt qua Tầng 2 Dungeon |
| **3** | **Quầy thu ngân**  | **Lv.1** *(Gốc)*  | 0 | Không giảm | Mặc định đầu game |
|  |  | **Lv.2** | 300 | Giảm thêm **10%** tốc độ trừ Reputation toàn quán | Vượt qua Tầng 2 Dungeon |
|  |  | **Lv.3** *(Max)* | 850 | Giảm thêm **20%** tốc độ trừ Reputation toàn quán | Vượt qua Tầng 4 Dungeon |
| **4** | **Không gian quán** | **Lv.1** *(Gốc)* | 0 | Không giảm | Mặc định đầu game |
|  |  | **Lv.2** | 400 | Tốc độ trừ Reputation của Thương nhân giảm từ \$-0.5 \\rightarrow \-0.35\\text{ đ/s}\$ | Tích lũy đạt 200 Reputation |
|  |  | **Lv.3** *(Max)* | 900 | Tốc độ trừ Reputation của Thương nhân giảm tiếp về \$-0.25\\text{ đ/s}\$ | Tích lũy đạt 400 Reputation |

## **7.7. Bảng ma trận item**

*Quy ước:*

* Nguồn mua: Mua trực tiếp từ NPC Trưởng làng Godwin tại làng vào các quãng nghỉ (Giai đoạn 1, 3, 5).  
* Cách sử dụng: Kéo thả từ Balo vào thanh Quick Item (tối đa 4 ô), bấm Tab để chuyển đổi và bấm R để kích hoạt/ném.  
* Không phải nguyên liệu nấu ăn, không dùng để chế biến món ăn.

| STT | Tên Vật phẩm | Phân loại | Giá mua (Gold) | Giới hạn xếp chồng (Stack) | Cơ chế hoạt động & Chỉ số chi tiết | Điều kiện mở bán tại Trưởng làng |
| :---- | :---- | :---- | :---- | :---- | :---- | :---- |
| **1** | **Bình Máu Hồi Phục**  | Hồi phục | **25** | 5 | • Hồi ngay lập tức **20 HP**. • Thời gian uống: 0.3s (nhân vật khựng nhẹ). | Có sẵn từ đầu game |
| **2** | **Lựu Đạn Nổ** | Sát thương diện rộng (AoE) | **40** | 5 | • Ném theo đường vòng cung tối đa 7m. • Gây **50 Damage vật lý** trong bán kính nổ 2.5m. • Đẩy lùi nhẹ các quái nhỏ ra xa tâm nổ. | Mở bán sau khi hạ Boss Tầng 1 |
| **3** | **Lựu Đạn Băng** | Khống chế | **50** | 5 | • Nổ phát tán khí lạnh bán kính 2.5m. • Gây **15 Damage** và **Đóng băng bất động** toàn bộ quái dính chiêu trong **2.0 giây** (Boss chỉ bị trói chân 1.0 giây). | Mở bán sau khi hạ Boss Tầng 2 |
| **4** | **Lựu Đạn Độc** | Sát thương theo thời gian (DoT) & Làm chậm | **45** | 5 | • Tạo một vùng khói độc bán kính 3.0m tồn tại trong **4.0 giây**. • Quái đứng trong vùng bị **Làm chậm 40%** tốc độ di chuyển. • Gây **8 Damage/0.5s** (tổng cộng 64 Damage nếu đứng trọn thời gian). | Mở bán sau khi hạ Boss Tầng 1 |

##

