using System.Windows;
using System.Windows.Controls;
using RouterTool.Helpers;
using RouterTool.Models;

namespace RouterTool.Views;

public partial class PresetDialog : Window
{
    public RoutePreset Preset { get; }

    public PresetDialog(
        RoutePreset preset,
        IEnumerable<NetworkAdapterInfo> adapters,
        IEnumerable<string> detectedGateways,
        IEnumerable<string> existingGroups)
    {
        InitializeComponent();
        Preset = preset;

        NameBox.Text = preset.Name;

        var groups = existingGroups.ToList();
        if (!groups.Contains("默认分组"))
        {
            groups.Insert(0, "默认分组");
        }
        GroupBox.ItemsSource = groups;
        GroupBox.Text = string.IsNullOrWhiteSpace(preset.Group) ? "默认分组" : preset.Group;

        DestinationBox.Text = preset.Destination;

        NetmaskBox.ItemsSource = IpNetworkHelper.CommonMasks;
        NetmaskBox.Text = string.IsNullOrWhiteSpace(preset.Netmask) ? "255.255.255.0" : preset.Netmask;

        GatewayBox.ItemsSource = detectedGateways.ToList();
        GatewayBox.Text = preset.Gateway;

        var adapterList = adapters.ToList();
        AdapterBox.ItemsSource = adapterList;
        AdapterBox.SelectedItem = preset.InterfaceIndex is > 0
            ? adapterList.FirstOrDefault(a => a.InterfaceIndex == preset.InterfaceIndex.Value) ?? adapterList.FirstOrDefault()
            : adapterList.FirstOrDefault();

        MetricBox.Text = preset.Metric is > 0 ? preset.Metric.Value.ToString() : string.Empty;
        PersistentCheck.IsChecked = preset.IsPersistent;
        PingTargetBox.Text = preset.PingTarget;
        NotesBox.Text = preset.Notes;
    }

    private void DestinationBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IpNetworkHelper.TryParseCidr(DestinationBox.Text, out _, out var mask))
        {
            NetmaskBox.Text = mask;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("请填写预设名称。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            NameBox.Focus();
            return;
        }

        string destination;
        string netmask;
        if (IpNetworkHelper.TryParseCidr(DestinationBox.Text, out var cidrDest, out var cidrMask))
        {
            destination = cidrDest;
            netmask = cidrMask;
        }
        else
        {
            destination = DestinationBox.Text.Trim();
            netmask = NetmaskBox.Text.Trim();
            if (IpNetworkHelper.TryParseIPv4(destination, out _) && IpNetworkHelper.IsValidSubnetMask(netmask))
            {
                destination = IpNetworkHelper.GetNetworkAddress(destination, netmask);
            }
        }

        if (!IpNetworkHelper.TryParseIPv4(destination, out _))
        {
            MessageBox.Show("目标网段/IP 格式无效，请输入如 192.168.10.0 或 192.168.10.0/24。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            DestinationBox.Focus();
            return;
        }

        if (!IpNetworkHelper.IsValidSubnetMask(netmask))
        {
            MessageBox.Show("子网掩码格式无效。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            NetmaskBox.Focus();
            return;
        }

        var gateway = GatewayBox.Text.Trim();
        if (!IpNetworkHelper.TryParseIPv4(gateway, out _))
        {
            MessageBox.Show("网关 IP 格式无效。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
            GatewayBox.Focus();
            return;
        }

        int? metric = null;
        if (!string.IsNullOrWhiteSpace(MetricBox.Text))
        {
            if (!int.TryParse(MetricBox.Text.Trim(), out var parsedMetric) || parsedMetric <= 0)
            {
                MessageBox.Show("跃点数必须为正整数，或留空。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                MetricBox.Focus();
                return;
            }
            metric = parsedMetric;
        }

        int? ifIndex = AdapterBox.SelectedItem is NetworkAdapterInfo { IsAutoOption: false, InterfaceIndex: > 0 } adapter
            ? adapter.InterfaceIndex
            : null;

        Preset.Name = name;
        Preset.Group = string.IsNullOrWhiteSpace(GroupBox.Text) ? "默认分组" : GroupBox.Text.Trim();
        Preset.Destination = destination;
        Preset.Netmask = netmask;
        Preset.Gateway = gateway;
        Preset.InterfaceIndex = ifIndex;
        Preset.Metric = metric;
        Preset.IsPersistent = PersistentCheck.IsChecked == true;
        Preset.PingTarget = PingTargetBox.Text.Trim();
        Preset.Notes = NotesBox.Text.Trim();

        DialogResult = true;
    }
}
