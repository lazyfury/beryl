namespace Sandbox.Game.Demos;

/// <summary>Creates demo scenes by name.</summary>
internal static class DemoFactory
{
    public const string DefaultName = "showcase";

    public static readonly string[] AvailableNames = ["showcase", "physics", "stress", "ui", "3d", "graybox", "model", "atlas", "lighting", "snake", "tetris", "sensor", "architecture"];

    public static IDemo Create(string name)
    {
        var normalized = name.Trim().ToLowerInvariant();

        return normalized switch
        {
            "showcase" => new ShowcaseDemo(),
            "physics" => new PhysicsPlaygroundDemo(),
            "stress" => new BatchStressDemo(),
            "ui" => new UiDemo(),
            "3d" => new ThreeDDemo(),
            "graybox" => new GrayboxDemo(),
            "model" => new ModelDemo(),
            "atlas" => new AtlasDemo(),
            "lighting" => new LightingDemo(),
            "snake" => new SnakeDemo(),
            "tetris" => new TetrisDemo(),
            "sensor" => new SensorDemo(),
            "architecture" => new ArchitectureGraphDemo(),
            _ => throw new ArgumentException(
                $"Unknown demo '{name}'. Available demos: {string.Join(", ", AvailableNames)}.",
                nameof(name)),
        };
    }
}
