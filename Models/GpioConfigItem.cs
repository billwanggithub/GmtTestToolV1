namespace GmtTestTool.Models
{
    public class GpioConfigItem
    {
        public int Port { get; set; }
        public int Pin { get; set; }
        public int Mode { get; set; }
        public bool Value { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
    }
}
