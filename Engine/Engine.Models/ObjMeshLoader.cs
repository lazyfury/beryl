using System.Globalization;
using System.Numerics;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;

namespace Engine.Models;

/// <summary>
/// Loads Wavefront OBJ triangle/polygon meshes into GPU-backed <see cref="MeshAsset"/> instances.
/// Supports <c>v</c>, <c>vt</c>, <c>vn</c> and <c>f</c> records (including <c>v</c>, <c>v/vt</c>,
/// <c>v//vn</c>, <c>v/vt/vn</c>, fan-triangulated polygons and negative relative indices).
/// Normals are used when present; otherwise flat per-face normals are generated. Materials/groups
/// are ignored (geometry only). Single-threaded: requires a current graphics context.
/// </summary>
public sealed class ObjMeshLoader : IAssetLoader<MeshAsset>
{
    private const int MaxVertices = ushort.MaxValue;
    private const float MaxCoordinateMagnitude = 1e9f;
    private readonly IGraphicsDevice _device;
    private readonly AssetLoadLimits _limits;

    /// <summary>Creates an OBJ mesh loader bound to an initialized graphics device.</summary>
    /// <param name="device">Initialized graphics device (context current on the calling thread).</param>
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the graphics device is not initialized.</exception>
    public ObjMeshLoader(IGraphicsDevice device, AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(device);

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException(
                "The graphics device must be initialized before creating an OBJ mesh loader.");
        }

        _device = device;
        _limits = limits ?? AssetLoadLimits.Default;
    }

    /// <summary>Loads an OBJ file from disk.</summary>
    /// <param name="fullPath">Resolved absolute path to the OBJ file.</param>
    /// <returns>A mesh asset owning the created GPU mesh.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fullPath"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file cannot be read or parsed.</exception>
    public MeshAsset Load(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);

        string content;
        try
        {
            var info = new FileInfo(fullPath);
            if (info.Exists && info.Length > _limits.MaxFileBytes)
            {
                throw new AssetLoadException(
                    $"OBJ file '{fullPath}' is {info.Length} bytes, exceeding the limit of {_limits.MaxFileBytes} bytes.");
            }

            content = File.ReadAllText(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read OBJ file '{fullPath}': {exception.Message}", exception);
        }

        return Parse(_device, content, fullPath, _limits);
    }

    /// <summary>
    /// Parses OBJ source text and uploads the resulting geometry as a GPU mesh asset.
    /// </summary>
    /// <param name="device">Initialized graphics device (context current).</param>
    /// <param name="content">OBJ text content.</param>
    /// <param name="sourceName">Optional source label used in diagnostics.</param>
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <returns>A mesh asset owning the created GPU mesh; the caller must dispose it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="device"/> or <paramref name="content"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the device is not initialized.</exception>
    /// <exception cref="AssetLoadException">Thrown when the OBJ data is malformed or exceeds limits.</exception>
    public static MeshAsset Parse(
        IGraphicsDevice device,
        string content,
        string sourceName = "<memory>",
        AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(content);
        var effectiveLimits = limits ?? AssetLoadLimits.Default;

        if (!device.IsInitialized)
        {
            throw new InvalidOperationException(
                "The graphics device must be initialized before loading a mesh.");
        }

        if ((long)content.Length > effectiveLimits.MaxFileBytes)
        {
            throw new AssetLoadException(
                $"{sourceName}: OBJ content length {content.Length} exceeds the limit of {effectiveLimits.MaxFileBytes} characters.");
        }

        var positions = new List<Vector3>();
        var texCoords = new List<Vector2>();
        var normals = new List<Vector3>();
        var vertices = new List<MeshVertex>();
        var indices = new List<ushort>();
        var boundsMin = new Vector3(float.PositiveInfinity);
        var boundsMax = new Vector3(float.NegativeInfinity);

        var lineStart = 0;
        var lineNumber = 0;

        while (lineStart < content.Length)
        {
            lineNumber++;

            if (lineNumber > effectiveLimits.MaxObjLines)
            {
                throw Error(sourceName, lineNumber, $"OBJ exceeds the limit of {effectiveLimits.MaxObjLines} lines.");
            }

            var newlineIndex = content.IndexOf('\n', lineStart);
            var lineEnd = newlineIndex >= 0 ? newlineIndex : content.Length;
            var rawLineLength = lineEnd - lineStart;

            if (rawLineLength > effectiveLimits.MaxObjLineLength + 1)
            {
                throw Error(
                    sourceName,
                    lineNumber,
                    $"OBJ line length {rawLineLength} exceeds the limit of {effectiveLimits.MaxObjLineLength} characters.");
            }

            ReadOnlySpan<char> line = content.AsSpan(lineStart, rawLineLength);
            if (!line.IsEmpty && line[^1] == '\r')
            {
                line = line[..^1];
            }

            lineStart = newlineIndex >= 0 ? newlineIndex + 1 : content.Length;

            var commentIndex = line.IndexOf('#');
            if (commentIndex >= 0)
            {
                line = line[..commentIndex];
            }

            line = line.Trim();
            if (line.IsEmpty)
            {
                continue;
            }

            var tokens = line.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                continue;
            }

            switch (tokens[0])
            {
                case "v":
                    RequireTokenCount(tokens, 4, "vertex", sourceName, lineNumber);
                    if (positions.Count >= effectiveLimits.MaxObjPositions)
                    {
                        throw Error(
                            sourceName,
                            lineNumber,
                            $"OBJ exceeds the limit of {effectiveLimits.MaxObjPositions} vertex records.");
                    }

                    positions.Add(ParseVector3(tokens, 1, "vertex", sourceName, lineNumber));
                    break;

                case "vt":
                    if (tokens.Length < 2)
                    {
                        throw Error(sourceName, lineNumber, "Texture coordinate requires at least a u value.");
                    }

                    if (texCoords.Count >= effectiveLimits.MaxObjTexCoords)
                    {
                        throw Error(
                            sourceName,
                            lineNumber,
                            $"OBJ exceeds the limit of {effectiveLimits.MaxObjTexCoords} texture-coordinate records.");
                    }

                    var u = ParseFloat(tokens[1], "texture coordinate u", sourceName, lineNumber);
                    var v = tokens.Length >= 3
                        ? ParseFloat(tokens[2], "texture coordinate v", sourceName, lineNumber)
                        : 0f;
                    texCoords.Add(new Vector2(u, v));
                    break;

                case "vn":
                    RequireTokenCount(tokens, 4, "normal", sourceName, lineNumber);
                    if (normals.Count >= effectiveLimits.MaxObjNormals)
                    {
                        throw Error(
                            sourceName,
                            lineNumber,
                            $"OBJ exceeds the limit of {effectiveLimits.MaxObjNormals} normal records.");
                    }

                    var normal = ParseVector3(tokens, 1, "normal", sourceName, lineNumber);
                    if (normal.LengthSquared() < 1e-12f)
                    {
                        throw Error(sourceName, lineNumber, "Normal must not be zero.");
                    }

                    normals.Add(Vector3.Normalize(normal));
                    break;

                case "f":
                    {
                        if (tokens.Length < 4)
                        {
                            throw Error(sourceName, lineNumber, "Face requires at least three vertices.");
                        }

                        var cornerCount = tokens.Length - 1;
                        if (cornerCount > effectiveLimits.MaxObjFaceCorners)
                        {
                            throw Error(
                                sourceName,
                                lineNumber,
                                $"OBJ face has {cornerCount} corners, exceeding the limit of {effectiveLimits.MaxObjFaceCorners}.");
                        }

                        var corners = new FaceCorner[cornerCount];
                        for (var cornerIndex = 0; cornerIndex < cornerCount; cornerIndex++)
                        {
                            corners[cornerIndex] = ParseFaceCorner(
                                tokens[cornerIndex + 1],
                                positions.Count,
                                texCoords.Count,
                                normals.Count,
                                sourceName,
                                lineNumber);
                        }

                        var faceNormal = ComputeFaceNormal(positions, corners, sourceName, lineNumber);
                        var baseVertexIndex = vertices.Count;

                        for (var cornerIndex = 0; cornerIndex < cornerCount; cornerIndex++)
                        {
                            if (vertices.Count >= MaxVertices)
                            {
                                throw Error(
                                    sourceName,
                                    lineNumber,
                                    $"Mesh exceeds the 16-bit index limit ({MaxVertices} vertices).");
                            }

                            var corner = corners[cornerIndex];
                            var position = positions[corner.Position];
                            var vertexNormal = corner.Normal.HasValue ? normals[corner.Normal.Value] : faceNormal;
                            var uv = corner.TexCoord.HasValue ? texCoords[corner.TexCoord.Value] : Vector2.Zero;
                            vertices.Add(new MeshVertex(position, vertexNormal, Color.White, uv));
                            boundsMin = Vector3.Min(boundsMin, position);
                            boundsMax = Vector3.Max(boundsMax, position);
                        }

                        for (var cornerIndex = 1; cornerIndex < cornerCount - 1; cornerIndex++)
                        {
                            indices.Add((ushort)baseVertexIndex);
                            indices.Add((ushort)(baseVertexIndex + cornerIndex));
                            indices.Add((ushort)(baseVertexIndex + cornerIndex + 1));
                        }

                        break;
                    }

                default:
                    // Groups, objects, smoothing groups, materials and free-form records are ignored.
                    break;
            }
        }

        if (vertices.Count == 0 || indices.Count == 0)
        {
            throw new AssetLoadException($"{sourceName}: OBJ contains no face geometry.");
        }

        Mesh? mesh = null;
        try
        {
            mesh = Mesh.Create(device, vertices.ToArray(), indices.ToArray());
            return new MeshAsset(mesh, boundsMin, boundsMax);
        }
        catch (AssetLoadException)
        {
            mesh?.Dispose();
            throw;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or GraphicsException)
        {
            mesh?.Dispose();
            throw new AssetLoadException($"{sourceName}: Failed to create GPU mesh: {exception.Message}", exception);
        }
    }

    private readonly record struct FaceCorner(int Position, int? TexCoord, int? Normal);

    private static FaceCorner ParseFaceCorner(
        string token,
        int positionCount,
        int texCoordCount,
        int normalCount,
        string sourceName,
        int lineNumber)
    {
        var parts = token.Split('/');
        if (parts.Length is < 1 or > 3 || parts[0].Length == 0)
        {
            throw Error(sourceName, lineNumber, $"Invalid face corner '{token}'.");
        }

        var position = ResolveIndex(parts[0], positionCount, "vertex", sourceName, lineNumber, token);

        int? texCoord = null;
        if (parts.Length >= 2 && parts[1].Length > 0)
        {
            texCoord = ResolveIndex(parts[1], texCoordCount, "texture coordinate", sourceName, lineNumber, token);
        }

        int? normal = null;
        if (parts.Length == 3 && parts[2].Length > 0)
        {
            normal = ResolveIndex(parts[2], normalCount, "normal", sourceName, lineNumber, token);
        }

        return new FaceCorner(position, texCoord, normal);
    }

    private static int ResolveIndex(
        string text,
        int count,
        string kind,
        string sourceName,
        int lineNumber,
        string token)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var raw) || raw == 0)
        {
            throw Error(sourceName, lineNumber, $"Invalid {kind} index in face corner '{token}'.");
        }

        var index = raw > 0 ? raw - 1 : count + raw;
        if (index < 0 || index >= count)
        {
            throw Error(
                sourceName,
                lineNumber,
                $"{kind} index {raw} in face corner '{token}' is out of range (defined: {count}).");
        }

        return index;
    }

    private static Vector3 ComputeFaceNormal(
        List<Vector3> positions,
        FaceCorner[] corners,
        string sourceName,
        int lineNumber)
    {
        var normal = Vector3.Zero;
        for (var i = 0; i < corners.Length; i++)
        {
            var current = positions[corners[i].Position];
            var next = positions[corners[(i + 1) % corners.Length].Position];
            normal += Vector3.Cross(current, next);
        }

        if (normal.LengthSquared() < 1e-12f)
        {
            throw Error(sourceName, lineNumber, "Face is degenerate (zero area).");
        }

        return Vector3.Normalize(normal);
    }

    private static Vector3 ParseVector3(string[] tokens, int offset, string kind, string sourceName, int lineNumber)
    {
        var x = ParseFloat(tokens[offset], $"{kind} x", sourceName, lineNumber);
        var y = ParseFloat(tokens[offset + 1], $"{kind} y", sourceName, lineNumber);
        var z = ParseFloat(tokens[offset + 2], $"{kind} z", sourceName, lineNumber);

        if (MathF.Abs(x) > MaxCoordinateMagnitude ||
            MathF.Abs(y) > MaxCoordinateMagnitude ||
            MathF.Abs(z) > MaxCoordinateMagnitude)
        {
            throw Error(
                sourceName,
                lineNumber,
                $"{kind} components must not exceed magnitude {MaxCoordinateMagnitude:G}.");
        }

        return new Vector3(x, y, z);
    }

    private static float ParseFloat(string text, string label, string sourceName, int lineNumber)
    {
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !float.IsFinite(value))
        {
            throw Error(sourceName, lineNumber, $"Invalid {label} value '{text}'.");
        }

        return value;
    }

    private static void RequireTokenCount(string[] tokens, int minimum, string kind, string sourceName, int lineNumber)
    {
        if (tokens.Length < minimum)
        {
            throw Error(sourceName, lineNumber, $"Malformed {kind} record: expected at least {minimum - 1} components.");
        }
    }

    private static AssetLoadException Error(string sourceName, int lineNumber, string message) =>
        new($"{sourceName}:{lineNumber}: {message}");
}
