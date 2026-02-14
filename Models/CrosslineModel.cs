using ScottPlot;
using ScottPlot.Plottables;

namespace GmtTestTool.Models
{
    public class CrosslineModel
    {
        // 垂直線（可拖動）
        public VerticalLine vLine = new()
        {
            IsDraggable = true,
            IsVisible = false,
        };

        // 水平線（可拖動）
        public HorizontalLine hLine = new()
        {
            IsDraggable = true,
            IsVisible = false,
        };

        // 資料點
        public DataPoint? point = new();

        // 文字標籤
        public Text? xText;
    }
}
