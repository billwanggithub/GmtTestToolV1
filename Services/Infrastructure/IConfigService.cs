using System;
using System.Threading.Tasks;

namespace GmtTestTool.Services.Infrastructure
{
    /// <summary>
    /// 配置服務的統一介面
    /// </summary>
    /// <typeparam name="T">配置模型類型</typeparam>
    public interface IConfigService<T> where T : class, new()
    {
        /// <summary>
        /// 當前配置
        /// </summary>
        T CurrentConfig { get; }

        /// <summary>
        /// 配置變更事件
        /// </summary>
        event EventHandler<ConfigChangedEventArgs<T>>? ConfigChanged;

        /// <summary>
        /// 載入配置
        /// </summary>
        Task LoadAsync();

        /// <summary>
        /// 儲存配置
        /// </summary>
        Task SaveAsync();
    }

    /// <summary>
    /// 配置變更事件參數
    /// </summary>
    /// <typeparam name="T">配置模型類型</typeparam>
    public class ConfigChangedEventArgs<T> : EventArgs
    {
        /// <summary>
        /// 變更發送者（用於避免循環通知）
        /// </summary>
        public object? Sender { get; }

        /// <summary>
        /// 新配置
        /// </summary>
        public T NewConfig { get; }

        /// <summary>
        /// 建構函式
        /// </summary>
        public ConfigChangedEventArgs(T newConfig, object? sender = null)
        {
            NewConfig = newConfig;
            Sender = sender;
        }
    }
}
