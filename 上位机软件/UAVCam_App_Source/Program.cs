using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using UAVCam.Forms;

namespace UAVCam
{
    internal static class Program
    {
        // 单文件分发：AForge 依赖以嵌入资源形式存放在本 exe 内（见 UAVCam_App.csproj）。
        // 当 exe 同目录没有对应 DLL 时，运行时从嵌入资源加载。
        private static readonly Dictionary<string, string> EmbeddedAssemblies =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "AForge", "UAVCam.Embedded.AForge.dll" },
                { "AForge.Video", "UAVCam.Embedded.AForge.Video.dll" },
                { "AForge.Video.DirectShow", "UAVCam.Embedded.AForge.Video.DirectShow.dll" }
            };

        [STAThread]
        private static void Main()
        {
            // 必须在任何引用 AForge 类型的方法被 JIT 之前挂接解析事件。
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedAssembly;
            Run();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Run()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, args) =>
            {
                MessageBox.Show(
                    "界面线程发生未处理异常：\n" + args.Exception.Message,
                    "UAVCam_App",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            StartupResult result;
            using (var startup = new StartupForm())
            {
                if (startup.ShowDialog() != DialogResult.OK || startup.Result == null)
                {
                    return;
                }

                result = startup.Result;
            }

            Application.Run(new MainForm(result));
        }

        private static Assembly ResolveEmbeddedAssembly(object sender, ResolveEventArgs args)
        {
            string simpleName;
            try
            {
                simpleName = new AssemblyName(args.Name).Name;
            }
            catch
            {
                return null;
            }

            string resourceName;
            if (string.IsNullOrEmpty(simpleName) || !EmbeddedAssemblies.TryGetValue(simpleName, out resourceName))
            {
                return null;
            }

            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    var buffer = new byte[stream.Length];
                    int offset = 0;
                    while (offset < buffer.Length)
                    {
                        int read = stream.Read(buffer, offset, buffer.Length - offset);
                        if (read <= 0)
                        {
                            break;
                        }

                        offset += read;
                    }

                    return Assembly.Load(buffer);
                }
            }
            catch
            {
                // 资源加载失败时交回运行时按默认规则处理。
                return null;
            }
        }
    }
}
