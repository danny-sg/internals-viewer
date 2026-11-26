using System.Collections.Generic;
using InternalsViewer.UI.App.ViewModels.Query;

namespace InternalsViewer.UI.App.Tests.ViewModels.Query;

[Trait("Category", "Unit")]
public class QueryOptionsViewModelTests
{
    [Fact]
    public void IncludeCompilation_Is_Off_By_Default()
    {
        var options = new QueryOptionsViewModel();

        Assert.False(options.IncludeCompilation);

        Assert.True(options.CropToQuery);
    }

    [Fact]
    public void IncludeCompilation_Turns_Off_Crop_To_Query()
    {
        var options = new QueryOptionsViewModel();

        var changed = new List<string?>();

        options.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        options.IncludeCompilation = true;

        Assert.False(options.CropToQuery);

        Assert.False(options.Options.CropToQuery);

        Assert.Equal([nameof(QueryOptionsViewModel.CropToQuery), nameof(QueryOptionsViewModel.IncludeCompilation)], changed);
    }

    [Fact]
    public void Crop_To_Query_Turns_Off_IncludeCompilation()
    {
        var options = new QueryOptionsViewModel { IncludeCompilation = true };

        var changed = new List<string?>();

        options.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        options.CropToQuery = true;

        Assert.False(options.IncludeCompilation);

        Assert.Contains(nameof(QueryOptionsViewModel.IncludeCompilation), changed);
    }

    [Fact]
    public void Setting_The_Same_Value_Raises_Nothing()
    {
        var options = new QueryOptionsViewModel();

        var changed = new List<string?>();

        var saves = 0;

        options.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        options.Changed += () => saves++;

        options.IncludeCompilation = false;

        Assert.Empty(changed);

        Assert.Equal(0, saves);
    }
}
