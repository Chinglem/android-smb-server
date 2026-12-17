using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace SmbServerAndroid;

/// <summary>枚举本机可用于访问 SMB 的 IPv4 地址，并区分网络类型。</summary>
public static class NetHelper
{
    public sealed class Addr
    {
        public string Ip = "";
        public string Interface = "";
        /// <summary>本地化键，如 kind_wifi。</summary>
        public string KindKey = "kind_other";
        public string Kind => Loc.T(KindKey);
        public bool IsPrimary;
        public override string ToString() => $"{Ip}";
    }

    private static string Classify(string ifName)
    {
        var n = ifName.ToLowerInvariant();
        if (n.StartsWith("wlan")) return n == "wlan0" ? "kind_wifi" : "kind_hotspot";
        if (n.StartsWith("ap") || n.StartsWith("swlan") || n.StartsWith("softap")) return "kind_hotspot";
        if (n.StartsWith("rndis") || n.StartsWith("usb") || n.StartsWith("eth1")) return "kind_usb";
        if (n.StartsWith("eth")) return "kind_eth";
        if (n.StartsWith("tun") || n.StartsWith("ppp") || n.StartsWith("wg")) return "kind_vpn";
        if (n.StartsWith("rmnet") || n.StartsWith("ccmni") || n.StartsWith("pdp")) return "kind_cell";
        if (n.StartsWith("bt") || n.StartsWith("bnep")) return "kind_bt";
        return "kind_other";
    }

    private static int Rank(string kindKey) => kindKey switch
    {
        "kind_wifi" => 0,
        "kind_hotspot" => 1,
        "kind_eth" => 2,
        "kind_usb" => 3,
        "kind_bt" => 4,
        "kind_vpn" => 5,
        "kind_cell" => 6,
        _ => 8,
    };

    /// <summary>返回所有可用 IPv4 地址（已按优先级排序，第一个为主地址）。</summary>
    public static List<Addr> GetAddresses()
    {
        var result = new List<Addr>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); } catch { continue; }

                foreach (var ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    var ip = ua.Address.ToString();
                    if (ip.StartsWith("127.")) continue;
                    if (ip.StartsWith("169.254.")) continue; // 链路本地
                    if (ip == "0.0.0.0") continue;

                    result.Add(new Addr
                    {
                        Ip = ip,
                        Interface = ni.Name,
                        KindKey = Classify(ni.Name),
                    });
                }
            }
        }
        catch { }

        var ordered = result
            .GroupBy(a => a.Ip)
            .Select(g => g.First())
            .OrderBy(a => Rank(a.KindKey))
            .ThenBy(a => a.Interface, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ordered.Count > 0) ordered[0].IsPrimary = true;
        return ordered;
    }

    /// <summary>完整 UNC 连接地址。</summary>
    public static string UncPath(string ip, int port, string share)
    {
        var s = string.IsNullOrWhiteSpace(share) ? "share" : share.Trim();
        return port == 445 ? $"\\\\{ip}\\{s}" : $"\\\\{ip}@{port}\\{s}";
    }
}
