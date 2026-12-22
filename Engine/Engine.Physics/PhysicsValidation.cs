using System.Numerics;

namespace Engine.Physics;

/// <summary>Shared argument validation for physics components.</summary>
internal static class PhysicsValidation
{
    public static void Finite(float value, string paramName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be finite.");
        }
    }

    public static void Finite(Vector2 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Vector components must be finite.");
        }
    }

    public static void NonNegative(float value, string paramName)
    {
        Finite(value, paramName);

        if (value < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be non-negative.");
        }
    }

    public static void Positive(float value, string paramName)
    {
        Finite(value, paramName);

        if (value <= 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be greater than zero.");
        }
    }

    public static void Positive(Vector2 value, string paramName)
    {
        Positive(value.X, paramName);
        Positive(value.Y, paramName);
    }

    public static void UnitInterval(float value, string paramName)
    {
        Finite(value, paramName);

        if (value is < 0f or > 1f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must be between 0 and 1.");
        }
    }
}
