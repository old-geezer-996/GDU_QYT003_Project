using System;
using System.Collections.Generic;
using System.Text;

namespace UAVCam.Protocol
{
    /// <summary>十六进制显示与解析工具。</summary>
    public static class HexUtil
    {
        public static string ToHex(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(data.Length * 3 - 1);
            for (int i = 0; i < data.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(data[i].ToString("X2"));
            }

            return sb.ToString();
        }

        public static string ToHex(byte[] data, int offset, int count)
        {
            if (data == null || count <= 0)
            {
                return string.Empty;
            }

            var copy = new byte[count];
            Buffer.BlockCopy(data, offset, copy, 0, count);
            return ToHex(copy);
        }

        public static bool TryParse(string text, out byte[] bytes, out string error)
        {
            bytes = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                error = "请输入十六进制字节";
                return false;
            }

            string normalized = text.Replace("0x", " ")
                .Replace("0X", " ")
                .Replace(",", " ")
                .Replace("-", " ")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Replace("\t", " ");
            string[] parts = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var list = new List<byte>(parts.Length);
            if (parts.Length == 1 && parts[0].Length > 2 && parts[0].Length % 2 == 0)
            {
                // 允许连续写法，例如 AA0501...
                string s = parts[0];
                for (int i = 0; i < s.Length; i += 2)
                {
                    byte b;
                    if (!byte.TryParse(s.Substring(i, 2), System.Globalization.NumberStyles.HexNumber,
                            System.Globalization.CultureInfo.InvariantCulture, out b))
                    {
                        error = "包含非法十六进制字符";
                        return false;
                    }

                    list.Add(b);
                }

                bytes = list.ToArray();
                return true;
            }

            foreach (string part in parts)
            {
                byte b;
                if (!byte.TryParse(part, System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out b))
                {
                    error = "无法解析字节: " + part;
                    return false;
                }

                list.Add(b);
            }

            bytes = list.ToArray();
            return true;
        }
    }
}
