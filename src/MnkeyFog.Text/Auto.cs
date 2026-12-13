namespace MnkeyFog.Text;

/// <summary>
/// A marker type for a setting that should be auto-resolved from context rather
/// than being explicitly set to true or false. Used as the second option in a
/// <see cref="OneOf{T0, T1}"/> of <c>bool</c>, <c>Auto</c> configuration value (for
/// example <see cref="ModelNamer.DoRowColumnLabelling"/>).
/// </summary>
public readonly struct Auto {
    /// <summary>
    /// The singleton instance of <see cref="Auto"/>.
    /// </summary>
    public static readonly Auto Instance = default;
}
