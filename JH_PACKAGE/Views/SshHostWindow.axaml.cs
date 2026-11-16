using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Interactivity;
using JH_PACKAGE.Models;
using JH_PACKAGE.Services;

namespace JH_PACKAGE.Views;

/// <summary>자주 쓰는 SSH 접속 저장/관리. 편집 내용은 창을 닫을 때 파일로 기록된다.</summary>
public partial class SshHostWindow : Window
{
    public SshHostWindow()
    {
        InitializeComponent();
        HostList.ItemsSource = SshHostStore.Hosts;
        SshHostStore.Hosts.CollectionChanged += OnHostsChanged;
        UpdateEmptyHint();

        Closed += (_, _) => SshHostStore.Hosts.CollectionChanged -= OnHostsChanged;
    }

    private void OnHostsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateEmptyHint();

    private void UpdateEmptyHint() => EmptyHint.IsVisible = SshHostStore.Hosts.Count == 0;

    private void OnAddClick(object? sender, RoutedEventArgs e) => SshHostStore.Add();

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is SshHost host)
            SshHostStore.Remove(host);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
