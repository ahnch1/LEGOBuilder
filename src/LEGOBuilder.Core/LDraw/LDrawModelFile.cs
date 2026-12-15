using System.Globalization;
using System.Numerics;
using System.Text;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.LDraw;

/// <summary>
/// LDraw 모델 파일 (.ldr · .mpd) 가져오기 · 내보내기 (M8, 계획서 §6 확장 경로).
/// 대상은 부품 DB 의 "ldraw" 가 파일 하나인 부품 (기본 브릭 · 플레이트 · 타일 등). 여러 파일을 묶은 관절 부품은 건너뛰고 경고.
/// 좌표: LDraw (x, y, z) LDU = (20x, −20y, 20z) 앱 단위 (y 가 아래로), 부품 원점 = 본체 윗면 가운데.
/// LDraw 의 직사각형 기본 부품은 긴 변이 x 축 → 앱 부품이 W &lt; D (긴 변이 z) 면 −90° 를 더해 맞춤 (BaseYaw).
/// 회전이 y 축 45° 배수가 아니거나 모르는 부품 · 색은 경고하고 건너뜀 / 대신함.
/// </summary>
public static class LDrawModelFile
{
    const float Ldu = 20f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---- 내보내기 ----

    public static string Export(BrickModel model, Spec spec, ICollection<string>? warnings = null)
    {
        var sb = new StringBuilder();
        var name = model.Name.Length > 0 ? model.Name : "model";
        sb.Append("0 ").Append(name).Append('\n');
        sb.Append("0 Name: ").Append(name).Append(".ldr\n");
        sb.Append("0 Author: LEGOBuilder\n");
        sb.Append("0 BFC CERTIFY CCW\n");
        var skipped = 0;
        foreach (var b in model.Bricks)
        {
            if (FileOf(b.Part) is not { } file) { skipped++; continue; }
            var (pos, yaw) = ToLDraw(b, spec);
            var (s, c) = (MathF.Sin(yaw * MathF.PI / 180f), MathF.Cos(yaw * MathF.PI / 180f));
            var code = b.Color.Code >= 0 ? b.Color.Code : 71;
            sb.Append("1 ").Append(code.ToString(Inv));
            foreach (var v in new[] { pos.X, pos.Y, pos.Z, c, 0f, s, 0f, 1f, 0f, -s, 0f, c })
                sb.Append(' ').Append(Num(v));
            sb.Append(' ').Append(file).Append('\n');
        }
        if (skipped > 0) warnings?.Add($"LDraw 로 바꿀 수 없는 부품 {skipped}개는 뺐음 (관절 · 묶음 부품)");
        return sb.ToString();
    }

    /// <summary>블록 → LDraw 위치 (LDU) · y 회전 각도 (도)</summary>
    public static (Vector3 Pos, float Yaw) ToLDraw(BrickInstance b, Spec spec)
    {
        var p = b.Part;
        var center = Placement.LocalToWorld(Origin(p), b.Pivot(spec), b.AngleDeg);
        return (new Vector3(center.X * Ldu, -center.Y * Ldu, center.Z * Ldu), b.AngleDeg + BaseYaw(p));
    }

    /// <summary>
    /// 앱 부품 → LDraw 부품 방향 차이. 기본 블록은 앱이 W×D (D 가 z), LDraw 는 긴 변이 x → W &lt; D 면 −90°.
    /// 특수 부품 (M6) 은 LDraw 좌표 그대로 변환한 모양이라 0°.
    /// </summary>
    static float BaseYaw(PartDef p) => p.IsBasic && p.W < p.D ? -90f : 0f;

    /// <summary>LDraw 부품 원점의 로컬 위치: 부품에 적힌 값 (LDraw 에서 변환한 부품), 없으면 본체 윗면 가운데</summary>
    static Vector3 Origin(PartDef p) => p.LDrawOrigin ?? new Vector3((p.W - 1) * 0.5f, p.Height, (p.D - 1) * 0.5f);

    static string? FileOf(PartDef p) =>
        p.LDraw is { Length: > 0 } f && !f.Contains('+') && p.Joints.Count == 0 ? f.Trim().ToLowerInvariant() : null;

    static string Num(float v)
    {
        var r = MathF.Round(v, 4);
        return (r == 0f ? 0f : r).ToString("0.####", Inv);
    }

    // ---- 가져오기 ----

    /// <summary>.ldr · .mpd 글을 모델로 (바닥판은 블록 범위 + 여백 2칸, 블록이 바닥판 위 칸 0 부터 오게 옮김)</summary>
    public static BrickModel Import(string text, PartDb db, string name)
    {
        var files = SplitMpd(text);
        var byFile = db.Parts.Where(p => FileOf(p) != null).GroupBy(p => FileOf(p)!).ToDictionary(g => g.Key, g => g.First());
        var bricks = new List<(PartDef Part, Vector3 Center, float Yaw, LegoColor Color)>();
        var warnings = new List<string>();
        var unknown = new Dictionary<string, int>(StringComparer.Ordinal);
        var tilted = 0;
        var main = files.Count > 0 ? files[0].Name : "";
        Walk(main, Matrix4x4.Identity, 16, 0);

        void Walk(string file, Matrix4x4 m, int parentColor, int depth)
        {
            if (depth > 16 || !files.Any(f => f.Name == file)) return;
            foreach (var line in files.First(f => f.Name == file).Lines)
            {
                var t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 15 || t[0] != "1") continue;
                var v = new float[12];
                var ok = int.TryParse(t[1], NumberStyles.Integer, Inv, out var code);
                for (var i = 0; i < 12 && ok; i++) ok = float.TryParse(t[2 + i], NumberStyles.Float, Inv, out v[i]);
                if (!ok) continue;
                if (code == 16) code = parentColor;
                var refName = string.Join(" ", t.Skip(14)).Trim().ToLowerInvariant().Replace('\\', '/');
                // LDraw 행: x' = a·u + b·v + c·w + x  → 행 벡터 행렬로 (전치)
                var local = new Matrix4x4(v[3], v[6], v[9], 0f, v[4], v[7], v[10], 0f, v[5], v[8], v[11], 0f, v[0], v[1], v[2], 1f);
                var world = local * m;
                if (files.Any(f => f.Name == refName)) { Walk(refName, world, code, depth + 1); continue; }
                var key = refName.Contains('/') ? refName[(refName.LastIndexOf('/') + 1)..] : refName;
                if (!byFile.TryGetValue(key, out var part)) { unknown[key] = unknown.TryGetValue(key, out var n) ? n + 1 : 1; continue; }
                // 똑바로 선 부품만: y 축이 (0, 1, 0) 그대로
                if (MathF.Abs(world.M22 - 1f) > 1e-3f || MathF.Abs(world.M21) > 1e-3f || MathF.Abs(world.M23) > 1e-3f) { tilted++; continue; }
                var yaw = MathF.Atan2(world.M31, world.M11) * 180f / MathF.PI; // M31 = c = sin, M11 = a = cos
                var color = Palette.Current.TryGet(code, out var c) ? c : Palette.Fallback;
                if (!Palette.Current.TryGet(code, out _)) warnings.Add($"모르는 색 번호 {code} → {color.Name}");
                bricks.Add((part, new Vector3(world.M41, world.M42, world.M43) / Ldu, yaw, color));
            }
        }

        foreach (var (file, n) in unknown.OrderByDescending(kv => kv.Value)) warnings.Add($"모르는 부품 {file} ({n}개) 뺌");
        if (tilted > 0) warnings.Add($"눕히거나 기울인 부품 {tilted}개 뺌 (y 축 회전만 지원)");

        var placed = new List<BrickInstance>();
        var offGrid = 0;
        foreach (var (part, c, yaw, color) in bricks)
        {
            var deg = yaw - BaseYaw(part);
            var r = Placement.Mod8((int)MathF.Round(deg / Spec.RotationStep));
            if (MathF.Abs(Delta(deg, r * Spec.RotationStep)) > 1f) offGrid++;
            var angle = Placement.AngleDeg(r);
            // 가운데 (윗면) → 피벗: 앱 y 는 위가 +
            var top = new Vector3(c.X, -c.Y, c.Z);
            var pivot = top - Placement.RotateY(Origin(part), angle);
            placed.Add(new BrickInstance(part, pivot.X, (int)MathF.Round(pivot.Y / db.Spec.PlateH), pivot.Z, r, color));
        }
        if (offGrid > 0) warnings.Add($"45° 배수가 아닌 회전 {offGrid}개는 가까운 각도로");
        return Normalize(placed, db.Spec, name, warnings);
    }

    static float Delta(float a, float b) => ((a - b) % 360f + 540f) % 360f - 180f;

    /// <summary>블록이 바닥판 칸 2 부터 · 높이 0 부터 오게 옮기고 바닥판을 붙임. x · z 는 칸(또는 반 칸)에 맞춤</summary>
    static BrickModel Normalize(List<BrickInstance> bricks, Spec spec, string name, List<string> warnings)
    {
        const int margin = 2;
        warnings = warnings.Distinct().ToList();
        BrickModel model;
        if (bricks.Count == 0)
        {
            model = new BrickModel { Name = name, Baseplate = new Baseplate(16, 16, Palette.TryResolve("green", out var g0) ? g0 : Palette.Fallback) };
            model.Warnings.AddRange(warnings);
            return model;
        }
        var bounds = bricks.Aggregate(Bounds3.Empty, (b, x) => b.Encapsulate(x.WorldBounds(spec)));
        var dx = margin - MathF.Round(bounds.Min.X + 0.5f);
        var dz = margin - MathF.Round(bounds.Min.Z + 0.5f);
        var dy = -bricks.Min(b => b.Y);
        var w = (int)MathF.Ceiling(bounds.Max.X - bounds.Min.X) + margin * 2;
        var d = (int)MathF.Ceiling(bounds.Max.Z - bounds.Min.Z) + margin * 2;
        var green = Palette.TryResolve("green", out var gc) ? gc : Palette.Fallback;
        model = new BrickModel { Name = name, Baseplate = new Baseplate(Math.Max(w, 8), Math.Max(d, 8), green) };
        foreach (var b in bricks)
            model.Bricks.Add(b with { X = Snap(b.X + dx), Y = b.Y + dy, Z = Snap(b.Z + dz) });
        model.Warnings.AddRange(warnings);
        return model;
    }

    static float Snap(float v) => MathF.Round(v * 2f) / 2f;

    /// <summary>.mpd 는 "0 FILE 이름" 마다 나눔, .ldr 은 파일 하나 (첫 파일 = 주 모델)</summary>
    static List<(string Name, List<string> Lines)> SplitMpd(string text)
    {
        var files = new List<(string Name, List<string> Lines)>();
        List<string>? cur = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("0 FILE ", StringComparison.OrdinalIgnoreCase))
            {
                cur = new List<string>();
                files.Add((line.Substring(7).Trim().ToLowerInvariant().Replace('\\', '/'), cur));
                continue;
            }
            if (line.StartsWith("0 NOFILE", StringComparison.OrdinalIgnoreCase)) { cur = null; continue; }
            if (cur == null)
            {
                if (files.Count > 0) continue;
                cur = new List<string>();
                files.Add(("", cur));
            }
            cur.Add(line);
        }
        return files;
    }
}
