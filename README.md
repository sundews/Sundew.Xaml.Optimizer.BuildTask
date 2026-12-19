# Sundew.Xaml.Optimizer.BuildTask

This project contains a MSBuild task that can be used to optimize XAML files at build time.

## Usage
* Reference the [Sundew.Xaml.Optimizer.BuildTask](https://www.nuget.org/packages/Sundew.Xaml.Optimizer.BuildTask) package
* Reference an optimizer package(s)
* Configure the optimizers by placing "settings.sxos" json file(s) in the "sxos" folder in the project root. Only analyzers enabled by the config will be executed. See [Sample](https://github.com/sundews/Sundew.Xaml.Optimizers.Wpf/tree/master/Source/Sundew.Xaml.Optimizers.Wpf/content/Sundew.Xaml.Optimizers.sxos).
* Build

## Creating custom optimizers
To implement a XamlOptimizer refer to: [Sundew.Xaml.Optimization](https://github.com/sundews/Sundew.Xaml.Optimization)

Optimizers must keep the line count of a xaml file (the columns may change), so that compiler messages, debugging and XAML Hot Reload map to the right line. An optimizer that removes lines adds whitespace with the missing line breaks in their place; line breaks in text it adds are written as character references, so they add no line. The build task reports a change as warning SXO0001. To report it as a message instead, add `"LineCountChange": "Info"` to a .sxos file. If any .sxos file sets `"Warning"`, it stays a warning.