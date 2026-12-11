using System;
using System.Collections.Generic;

/// <summary>
/// Dữ liệu 1 level (JSON, đọc bằng JsonUtility).
/// - road: tên asset RoadMapSO (vd "RoadMap_Network") → chọn RoadMapBuilder trong scene có map trùng tên.
/// - columns: nội dung từng cột trên road. (x, y) = 1 ô bất kỳ của cột theo toạ độ lưới map (x sang phải, y xuống, 0 = góc trên trái).
///   cars: từ xe ĐẦU (sát miệng ra của cột, ra trước) tới xe cuối. Màu = phần sau "CarColor-" của material. "" = ô trống.
///   Tiền tố "?" = xe ẩn (vd "?Red": xe đỏ phủ sprite dấu hỏi, lộ màu khi rời cột). Dùng được cả ở lot.
///   "Key:Màu" (cột road) / "Lock:Màu" (lot): chìa / ổ khoá có màu, chìa đầu cột bay vào ổ CÙNG MÀU ở hàng 0 lot.
///   "MàuXe+Key:MàuChìa" (vd "Blue+Key:Red"): xe xanh chở chìa đỏ — còn chìa thì chỉ chạy vòng trên road (không đỗ),
///   giao chìa xong thành xe xanh thường, đỗ vào cột hợp màu. "Key:Màu" (không ghi màu xe) = xe đen mặc định, giao xong biến mất.
///   Hậu tố "#id" = link (vd "Red#1" ở cột này + "Blue#1" ở cột khác): 2 xe cùng id nối nhau, chỉ ra khi cả 2 là xe đầu cột.
/// - lot: các cột khu dưới (giữa 2 bãi cỏ), trái → phải; cars từ xe đầu (trên cùng) xuống.
/// - coin: coin thưởng khi thắng level (0 = mặc định "Coin thắng" trên MapGameController).
/// - roadCapacity: số xe tối đa được chạy trên road cùng lúc (biển "n/max"). Đầy → không tap lot được. 0 = không giới hạn.
/// - tutorial: các bước hướng dẫn {lot, text} (xem TutorialStep). Có bước → level tutorial (MapGameController.Tutorial).
/// </summary>
[Serializable]
public class LevelData
{
    public string road;
    public int roadCapacity;
    /// <summary>Coin thưởng khi thắng (0 = dùng mặc định của MapGameController).</summary>
    public int coin;
    public List<ColumnData> columns = new();
    public List<LotColumnData> lot = new();
    /// <summary>
    /// Các bước hướng dẫn (level tutorial). Mỗi bước: tay trỏ xe đầu cột lot <c>lot</c> (0 = trái), badge <c>text</c>;
    /// <c>force</c> = phủ tối + chỉ tap được xe đó. Xe chạy xong (road yên) → bước kế. Hết bước → chơi tự do. Rỗng = level thường.
    /// </summary>
    public List<TutorialStep> tutorial = new();

    [Serializable]
    public class TutorialStep
    {
        public int lot;
        public string text;
        /// <summary>Bắt buộc: phủ tối chừa xe, chỉ tap được xe đó. false = chỉ gợi ý (tay + badge), tap thoải mái.</summary>
        public bool force;
    }

    [Serializable]
    public class ColumnData
    {
        public int x, y;
        public List<string> cars = new();
        /// <summary>Cột bị chặn (obstacle): barrier ở 2 miệng, ô có nón / dấu X — không nhận, không cho xe ra.</summary>
        public bool blocked;
        /// <summary>Màu xe (vd "Red"): container phủ kín cột, nóc dán sticker màu đó. Có cột màu đó được clear → container mở.</summary>
        public string container;
    }

    [Serializable]
    public class LotColumnData
    {
        public List<string> cars = new();
    }
}
