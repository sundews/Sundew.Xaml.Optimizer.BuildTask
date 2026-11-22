// --------------------------------------------------------------------------------------------------------------------
// <copyright file="XamlPlatformProviderTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Xaml.Optimizer.BuildTask.Tests;

using AwesomeAssertions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Sundew.Xaml.Optimization;
using Sundew.Xaml.Optimizer.BuildTask.Xaml;
using TUnit.Core;

public class XamlPlatformProviderTests
{
    /// <summary>
    /// An Avalonia desktop app targets a framework without a platform, such as net11.0, so the SDK leaves
    /// $(TargetPlatformIdentifier) empty. The platform is detected from the package reference instead.
    /// </summary>
    [Test]
    public void DetectFramework_WhenAvaloniaIsReferencedAndTargetPlatformIdentifierIsNull_ThenResultIsAvalonia()
    {
        var result = XamlPlatformProvider.DetectFramework(false, false, false, null, [Package("Avalonia")]);

        result.Should().Be(XamlPlatform.Avalonia);
    }

    [Test]
    public void DetectFramework_WhenAvaloniaIsReferencedAndTargetPlatformIdentifierIsEmpty_ThenResultIsAvalonia()
    {
        var result = XamlPlatformProvider.DetectFramework(false, false, false, string.Empty, [Package("Avalonia"), Package("Avalonia.Desktop")]);

        result.Should().Be(XamlPlatform.Avalonia);
    }

    /// <summary>
    /// Documents that detection needs the Avalonia package itself to be referenced directly. A project that only
    /// references Avalonia.Desktop, which brings Avalonia in transitively, falls back to WPF. The Avalonia templates
    /// reference Avalonia directly, so this is an edge rather than the common case.
    /// </summary>
    [Test]
    public void DetectFramework_WhenOnlyAvaloniaDesktopIsReferenced_ThenResultIsWPFAsAvaloniaIsNotReferencedDirectly()
    {
        var result = XamlPlatformProvider.DetectFramework(false, false, false, null, [Package("Avalonia.Desktop")]);

        result.Should().Be(XamlPlatform.WPF);
    }

    [Test]
    public void DetectFramework_WhenUseWPFIsSetAndTargetPlatformIdentifierIsWindows_ThenResultIsWPF()
    {
        var result = XamlPlatformProvider.DetectFramework(false, true, false, "Windows", []);

        result.Should().Be(XamlPlatform.WPF);
    }

    [Test]
    public void DetectFramework_WhenTargetPlatformIdentifierIsUap_ThenResultIsUWP()
    {
        var result = XamlPlatformProvider.DetectFramework(false, false, false, "UAP", []);

        result.Should().Be(XamlPlatform.UWP);
    }

    [Test]
    public void DetectFramework_WhenXamarinFormsIsReferenced_ThenResultIsXF()
    {
        var result = XamlPlatformProvider.DetectFramework(false, false, false, null, [Package("Xamarin.Forms")]);

        result.Should().Be(XamlPlatform.XF);
    }

    private static ITaskItem Package(string id)
    {
        return new TaskItem(id);
    }
}
