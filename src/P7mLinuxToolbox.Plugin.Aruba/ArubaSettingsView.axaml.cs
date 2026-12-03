// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace P7mLinuxToolbox.Plugin.Aruba;

public partial class ArubaSettingsView : UserControl
{
    public ArubaSettingsView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
