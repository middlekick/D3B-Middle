using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Jobs;

/// <summary>A profession of the character (D786).</summary>
internal sealed partial class JobRowViewModel
{
    private readonly Action<int> _select;

    /// <summary>Gets the profession.</summary>
    public int JobId { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its level.</summary>
    public string LevelText { get; }

    /// <summary>Gets what is left to the next level, and what the day brought.</summary>
    public string Detail { get; }

    /// <summary>Gets how far it is between its level and the next, in percent.</summary>
    public double Share { get; }

    /// <summary>Gets whether its ways show.</summary>
    public bool IsSelected { get; }

    /// <summary>Initializes a new instance of the <see cref="JobRowViewModel"/> class.</summary>
    /// <param name="jobId">The profession.</param>
    /// <param name="name">Its name.</param>
    /// <param name="levelText">Its level.</param>
    /// <param name="detail">What is left, and the day's.</param>
    /// <param name="share">How far it is, in percent.</param>
    /// <param name="isSelected">Whether its ways show.</param>
    /// <param name="select">Shows its ways.</param>
    public JobRowViewModel(int jobId, string name, string levelText, string detail, double share, bool isSelected, Action<int> select)
    {
        JobId = jobId;
        Name = name;
        LevelText = levelText;
        Detail = detail;
        Share = share;
        IsSelected = isSelected;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(JobId);
    }
}
