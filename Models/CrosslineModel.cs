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

        // 註解
        public Annotation? xAnnotation;
        public Annotation? yAnnotation;

        // 資料點和座標
        public DataPoint? point = new();
        public Coordinates? coordinates;

        // 文字標籤
        public Text? xText;
        public Text? yText;
    }
}
