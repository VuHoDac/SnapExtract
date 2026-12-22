namespace SnapExtract.Core.Ocr;

// Engine-neutral confidence in [0, 1]; adapters convert their native scale before constructing it.
public readonly record struct Confidence
{
    public Confidence(float value)
    {
        if (float.IsNaN(value) || value < 0f || value > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Confidence must be within [0, 1].");
        }

        Value = value;
    }

    public float Value { get; }

    // Engines may report scores marginally outside 0–100 (rounding); those are clamped, NaN is rejected.
    public static Confidence FromPercentage(float percentage)
    {
        if (float.IsNaN(percentage))
        {
            throw new ArgumentOutOfRangeException(nameof(percentage), percentage, "Confidence percentage must be a number.");
        }

        return new Confidence(Math.Clamp(percentage / 100f, 0f, 1f));
    }
}
