using System.Windows.Forms;

namespace UAVCam.UI
{
    /// <summary>开启双缓冲的 Panel，用于右侧可滚动型号功能面板。</summary>
    public class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }
}
