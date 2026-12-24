namespace Aigis.Render.Cinematic;

/// <summary>
/// GLSL for <see cref="CinematicPipeline"/>, compiled at run time (as the voxel bodies' shaders are). ASCII only: the compiler is
/// handed the string's length as its byte length. This half holds what every pass shares and the passes that fill the buffers; the
/// other half (<c>CinematicShaders.Screen.cs</c>) lights them.
/// </summary>
internal static partial class CinematicShaders
{
    /// <summary>The per-frame block and the helpers every pass shares. Mirrors <c>CinematicPipeline.FrameUniform</c>.</summary>
    private const string Common = """
        #version 450
        struct Light { vec4 positionRange; vec4 color; vec4 direction; vec4 cone; };
        layout(set = 0, binding = 0, std140) uniform Frame {
            mat4 viewProjection;
            mat4 shadow[5];          // 0 sun, 1 rain (straight down), 2.. spots
            vec4 eye;                // xyz, w time
            vec4 forward;            // the way the picture looks
            vec4 rayOrigin;          // the ray through uv, one unit deep = rayOrigin + rayRight * u + rayDown * v
            vec4 rayRight;
            vec4 rayDown;
            vec4 target;             // w, h, 1/w, 1/h of the internal picture
            vec4 depthRange;         // a, b: distance = b / (depth - a); z focal length
            vec4 sunDirection;       // xyz, w softness in texels
            vec4 sunColor;           // rgb, w 1 / shadow map size
            vec4 sh[9];
            vec4 ambient;            // rgb, w share of the sky's ambient
            vec4 fog;                // density, height falloff, base height, most opacity
            vec4 fogTint;            // rgb, w march distance (drawn units)
            vec4 scatter;            // sun, lights, anisotropy, metres per drawn unit
            vec4 weather;            // wetness, puddles, ripples, rain
            vec4 grade;              // exposure, contrast, saturation, temperature
            vec4 shadowTint;         // rgb, w bloom
            vec4 highlightTint;      // rgb, w wind
            vec4 sky;                // rotation, intensity, cell (radians), reflection
            vec4 skyShape;           // width, height, 1 has a sky, mips
            vec4 counts;             // lights, supersample
            Light lights[128];
        } f;

        const float PI = 3.14159265;

        float Hash1(vec2 p) {
            vec3 q = fract(vec3(p.xyx) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        vec3 Hash3(vec3 p) {
            p = fract(p * vec3(0.1031, 0.1030, 0.0973));
            p += dot(p, p.yxz + 33.33);
            return fract((p.xxy + p.yxx) * p.zyx);
        }

        float Noise(vec2 p) {
            vec2 i = floor(p);
            vec2 t = fract(p);
            t = t * t * (3.0 - 2.0 * t);
            return mix(mix(Hash1(i), Hash1(i + vec2(1, 0)), t.x), mix(Hash1(i + vec2(0, 1)), Hash1(i + vec2(1, 1)), t.x), t.y);
        }

        float Fbm(vec2 p) {
            return 0.5 * Noise(p) + 0.3 * Noise(p * 2.1 + 7.3) + 0.2 * Noise(p * 4.3 + 1.7);
        }

        // Interleaved gradient noise: neighbouring pixels cover the interval evenly, so a small blur removes it.
        float Dither(vec2 pixel) {
            return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
        }

        vec3 ToLinear(vec3 c) { return mix(c / 12.92, pow((max(c, 0.0) + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
        vec3 ToDisplay(vec3 c) { c = max(c, 0.0); return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }
        float Luma(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }
        """;

    /// <summary>Holes cut by a pattern: the picture and the shadow maps must agree on them.</summary>
    private const string Cutout = """
        // c = drawn units across the face, e = the face's extent in them.
        bool IsHole(int pattern, vec2 c, vec2 e, float amount) {
            if (pattern == 3) {
                float bar = max(0.09 * min(e.x, e.y), 1e-4);
                vec2 edge = min(c, e - c);
                if (min(edge.x, edge.y) < bar) return false;
                bool wide = e.x >= e.y;
                float along = wide ? c.x : c.y;
                float across = wide ? c.y : c.x;
                float span = wide ? e.y : e.x;
                float runLength = wide ? e.x : e.y;
                float bay = runLength / max(1.0, floor(runLength / (span * 1.1) + 0.5));
                float t = mod(along, 2.0 * bay) / bay;
                float path = (t < 1.0 ? t : 2.0 - t) * span;
                float slope = sqrt(1.0 + (span * span) / (bay * bay));
                bool brace = abs(across - path) < bar * 0.6 * slope;
                bool post = min(mod(along, bay), bay - mod(along, bay)) < bar * 0.45;
                return !(brace || post);
            }
            if (pattern == 4) {
                float pitch = max(amount, 1e-4);
                vec2 g = abs(fract(c / pitch) - 0.5);
                vec2 edge = min(c, e - c);
                return max(g.x, g.y) < 0.38 && min(edge.x, edge.y) > pitch * 0.3;
            }
            return false;
        }

        // Where on its face a point is (drawn units along the face's two axes) and how far the face runs along them.
        void FaceAxes(vec3 n, vec3 unit, vec3 extent, out vec2 c, out vec2 e) {
            vec3 a = abs(n);
            if (a.x > a.y && a.x > a.z) { c = vec2(unit.z, unit.y); e = extent.zy; }
            else if (a.y > a.z) { c = vec2(unit.x, unit.z); e = extent.xz; }
            else { c = vec2(unit.x, unit.y); e = extent.xy; }
            c *= e;
        }
        """;

    /// <summary>Instances: the push constant is the camera's matrix for the picture and a light's for its shadow map.</summary>
    public const string InstanceVertex = """
        #version 450
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        layout(location = 2) in vec4 row0;      // model rows: world.x/y/z = dot(row, vec4(p, 1))
        layout(location = 3) in vec4 row1;
        layout(location = 4) in vec4 row2;
        layout(location = 5) in vec4 color;
        layout(location = 6) in vec4 surface;   // roughness, metallic, texture layer + 1 (0 none, negative = one grey layer), tile
        layout(location = 7) in vec4 extra;     // voxel, emission, pattern + 16 turned + 32 mesh, amount
        layout(location = 8) in vec4 shape;     // radius, half length, kind, wet
        layout(push_constant) uniform Push { mat4 viewProjection; } pc;
        layout(location = 0) out vec3 vWorld;
        layout(location = 1) out vec3 vNormal;
        layout(location = 2) out vec3 vLocalNormal;
        layout(location = 3) out vec3 vUnit;
        layout(location = 4) flat out vec3 vExtent;
        layout(location = 5) flat out vec4 vColor;
        layout(location = 6) flat out vec4 vSurface;
        layout(location = 7) flat out vec4 vExtra;
        layout(location = 8) flat out vec4 vShape;

        void main() {
            vec3 p = position;
            int kind = int(shape.z + 0.5);
            float size = 1.0;
            if (kind == 1) { p *= shape.x; size = shape.x; }
            if (kind == 2) {
                p = vec3(position.x * shape.x, sign(position.y) * shape.y + (position.y - sign(position.y)) * shape.x, position.z * shape.x);
                size = shape.x;
            }
            vec4 q = vec4(p, 1.0);
            vWorld = vec3(dot(row0, q), dot(row1, q), dot(row2, q));
            // The three local axes in the world, and their lengths.
            vec3 ax = vec3(row0.x, row1.x, row2.x);
            vec3 ay = vec3(row0.y, row1.y, row2.y);
            vec3 az = vec3(row0.z, row1.z, row2.z);
            vec3 extent = vec3(length(ax), length(ay), length(az));
            vec3 inv = 1.0 / max(extent * extent, vec3(1e-12));
            vNormal = normalize(ax * (normal.x * inv.x) + ay * (normal.y * inv.y) + az * (normal.z * inv.z));
            vLocalNormal = normal;
            vExtent = extent * size;
            vUnit = extra.z > 31.5 ? position : position + 0.5; // a mesh keeps its own units, a box runs 0 to 1
            vColor = color;
            vSurface = surface;
            vExtra = extra;
            vShape = shape;
            gl_Position = pc.viewProjection * vec4(vWorld, 1.0);
        }
        """;

    /// <summary>An instance's depth for a shadow map, holes and all.</summary>
    public const string InstanceShadowFragment = """
        #version 450
        layout(location = 0) in vec3 vWorld;
        layout(location = 2) in vec3 vLocalNormal;
        layout(location = 3) in vec3 vUnit;
        layout(location = 4) flat in vec3 vExtent;
        layout(location = 7) flat in vec4 vExtra;
        """ + "\n" + Cutout + "\n" + """
        void main() {
            int pattern = int(vExtra.z + 0.5) % 16;
            if (pattern == 3 || pattern == 4) {
                vec2 c, e;
                FaceAxes(vLocalNormal, vUnit, vExtent, c, e);
                if (IsHole(pattern, c, e, vExtra.w)) discard;
            }
        }
        """;

    /// <summary>An instance's surface: its cubes, picture, pattern and water.</summary>
    public const string InstanceFragment = Common + "\n" + Cutout + "\n" + """
        layout(set = 0, binding = 3) uniform sampler2DArray surfaceTextures;
        layout(location = 0) in vec3 vWorld;
        layout(location = 1) in vec3 vNormal;
        layout(location = 2) in vec3 vLocalNormal;
        layout(location = 3) in vec3 vUnit;
        layout(location = 4) flat in vec3 vExtent;
        layout(location = 5) flat in vec4 vColor;
        layout(location = 6) flat in vec4 vSurface;
        layout(location = 7) flat in vec4 vExtra;
        layout(location = 8) flat in vec4 vShape;
        layout(location = 0) out vec4 outAlbedo;    // square root of linear rgb, metallic
        layout(location = 1) out vec4 outNormal;    // world normal, roughness
        layout(location = 2) out vec4 outEmission;  // rgb

        vec3 Texel(vec2 uv, vec2 dx, vec2 dy) {
            float layer = abs(vSurface.z) - 1.0;
            float r = 2.0 * textureGrad(surfaceTextures, vec3(uv, layer), dx, dy).r;
            if (vSurface.z < 0.0) return vec3(r);
            return vec3(r, 2.0 * textureGrad(surfaceTextures, vec3(uv, layer + 1.0), dx, dy).r, 2.0 * textureGrad(surfaceTextures, vec3(uv, layer + 2.0), dx, dy).r);
        }

        // Rings from drops: the slope they add to level water.
        vec2 Ripple(vec2 p, float t) {
            vec2 slope = vec2(0.0);
            for (int k = 0; k < 2; k++) {
                vec2 q = p * (k == 0 ? 5.0 : 8.0) + float(k) * 3.7;
                vec2 cell = floor(q);
                vec3 h = Hash3(vec3(cell, float(k)));
                float age = fract(t * (0.9 + 0.5 * h.z) + h.x * 7.0);
                vec2 d = fract(q) - (0.35 + 0.3 * h.xy);
                float r = length(d);
                float ring = sin((r - age * 0.42) * 50.0) * exp(-abs(r - age * 0.42) * 20.0) * (1.0 - age) * smoothstep(0.35, 0.25, r);
                slope += d / max(r, 1e-3) * ring;
            }
            return slope;
        }

        void main() {
            // Coverage below 1 is an ordered dither, as on the ordinary path.
            bool hole = vColor.a < 0.999 && Dither(gl_FragCoord.xy) >= vColor.a;
            int bits = int(vExtra.z + 0.5);
            int pattern = bits % 16;
            bool turned = (bits / 16) % 2 == 1;
            bool mesh = bits >= 32;
            vec3 n = normalize(vNormal);
            if (dot(n, f.eye.xyz - vWorld) < 0.0) n = -n;
            vec3 face = n; // the geometry's own normal, whatever relief does to n
            vec3 local = normalize(vLocalNormal);
            vec2 c, e;
            FaceAxes(local, vUnit, vExtent, c, e);
            vec2 dcx = dFdx(c), dcy = dFdy(c);
            vec3 pdx = dFdx(vWorld), pdy = dFdy(vWorld);
            // Holes are cut at the very end: a pixel thrown away here would leave its neighbours without derivatives.
            float strands = pattern == 4 ? max(abs(dcx.x) + abs(dcy.x), abs(dcx.y) + abs(dcy.y)) / max(vExtra.w, 1e-4) : 0.0;
            if (strands > 0.45) hole = hole || Dither(gl_FragCoord.xy + 13.0) < 0.55; // a net finer than the pixels is a veil
            else hole = hole || IsHole(pattern, c, e, vExtra.w);

            float metre = 1.0 / f.scatter.w; // drawn units per metre
            float voxel = vExtra.x;
            float rough = vSurface.x;
            float metal = vSurface.y;
            float tile = max(vSurface.w, 1e-4);
            vec3 base = vColor.rgb;
            vec3 emission = vec3(0.0);
            vec2 foot = max(abs(dcx) + abs(dcy), vec2(1e-7));

            // World directions of the face's two axes, from how c and the position change over the screen.
            float det = dcx.x * dcy.y - dcx.y * dcy.x;
            vec3 tu = vec3(1.0, 0.0, 0.0), tv = vec3(0.0, 0.0, 1.0);
            if (abs(det) > 1e-20) {
                tu = normalize((pdx * dcy.y - pdy * dcx.y) / det);
                tv = normalize((pdy * dcx.x - pdx * dcy.x) / det);
            }

            // The cube grid: cells fit the face exactly, so no cube is cut at an edge.
            vec2 size = vec2(1.0);
            vec2 id = vec2(0.0);
            vec2 inCell = vec2(0.5);
            vec2 centre = c;
            float grid = 0.0;
            float plane = dot(vWorld, face);
            vec3 h = vec3(0.5);
            if (voxel > 0.0) {
                size = mesh ? vec2(voxel) : e / max(floor(e / voxel + 0.5), vec2(1.0));
                vec2 g = c / size;
                id = floor(g);
                inCell = g - id;
                centre = (id + 0.5) * size;
                vec2 w = foot / size;
                grid = clamp(1.7 - 2.6 * max(w.x, w.y), 0.0, 1.0);
                h = Hash3(vec3(id, floor(plane / voxel + 0.5) + dot(abs(local), vec3(3.0, 7.0, 11.0))));
            }

            if (abs(vSurface.z) > 0.5) {
                vec2 s = turned ? vec2(-1.0, 1.0) : vec2(1.0, -1.0);
                vec2 uv = (turned ? c.yx : c) * s / tile + fract(vec2(plane * 1.7, plane * 2.3));
                vec2 ux = (turned ? dcx.yx : dcx) * s / tile;
                vec2 uy = (turned ? dcy.yx : dcy) * s / tile;
                vec3 fine = Texel(uv, ux, uy);
                vec3 t = fine;
                if (grid > 0.0) {
                    // One colour a cube: the picture averaged over the cube's own face, with a little of the fine grain kept.
                    vec2 uq = (turned ? centre.yx : centre) * s / tile + fract(vec2(plane * 1.7, plane * 2.3));
                    vec3 block = Texel(uq, vec2(size.x * 0.7, 0.0) / tile, vec2(0.0, size.y * 0.7) / tile);
                    t = mix(fine, mix(block, fine, 0.35), grid);
                }
                base *= t;
                // The picture's own light and dark as relief and wear.
                float height = Luma(fine);
                rough = clamp(rough + (1.0 - height) * 0.18, 0.05, 1.0);
                float fade = clamp(1.2 - max(foot.x, foot.y) / tile * 160.0, 0.0, 1.0);
                if (fade > 0.0) {
                    float o = 1.0 / 256.0;
                    float hu = Luma(Texel(uv + (turned ? vec2(0.0, s.y) : vec2(s.x, 0.0)) * o, ux, uy));
                    float hv = Luma(Texel(uv + (turned ? vec2(s.x, 0.0) : vec2(0.0, s.y)) * o, ux, uy));
                    n = normalize(n - fade * 0.35 * clamp(tu * (hu - height) + tv * (hv - height), vec3(-1.0), vec3(1.0)));
                }
            }

            vec2 m = mix(c, centre, grid) / metre;  // metres across the face, cube by cube
            vec2 p2 = c / metre;                    // and without the cubes
            vec2 e2 = e / metre;
            float px = max(foot.x, foot.y) / metre;
            if (pattern == 1) {
                // A building front: 3.1 m storeys, 2.6 m bays.
                vec2 bays = max(floor(e2 / vec2(2.6, 3.1)), vec2(1.0));
                vec2 b = p2 / e2 * bays;
                vec2 bid = floor(b);
                vec2 bf = b - bid;
                bool level = abs(local.y) > 0.5;
                float soft = px / 2.6 + 0.01;
                vec2 win = smoothstep(vec2(0.16, 0.26), vec2(0.16, 0.26) + soft, bf) * smoothstep(vec2(0.16), vec2(0.16) + soft, 1.0 - bf);
                float glass = level ? 0.0 : win.x * win.y;
                vec3 r = Hash3(vec3(bid, fract(dot(vExtent, vec3(1.3, 2.7, 3.9))) * 91.0 + dot(local, vec3(1.0, 2.0, 5.0))));
                float lit = step(r.x, vExtra.w) * glass;
                float mullion = smoothstep(0.02, 0.02 + soft, abs(bf.x - 0.5));
                vec3 warm = mix(vec3(1.0, 0.50, 0.16), vec3(1.0, 0.78, 0.46), r.y);
                if (r.z > 0.9) warm = vec3(0.6, 0.82, 1.0);
                float curtain = 0.45 + 0.55 * step(r.z * 0.7, bf.y);
                emission += warm * lit * mullion * curtain * (0.4 + r.y) * max(vExtra.y, 0.0);
                base = mix(base, vec3(0.06, 0.08, 0.11), glass);
                rough = mix(rough, 0.12, glass);
                base *= 1.0 - 0.25 * (level ? 0.0 : smoothstep(0.93, 0.95, bf.y));
            } else if (pattern == 2) {
                float s = fract((m.x + m.y) / max(vExtra.w / metre, 0.02) * 0.5);
                base = s < 0.5 ? vec3(0.95, 0.66, 0.05) : vec3(0.045);
            } else if (pattern == 5) {
                float pitch = max(vExtra.w / metre, 0.05);
                vec2 bays = max(floor(e2 / pitch + 0.5), vec2(1.0));
                vec2 bid = floor(p2 / e2 * bays);
                vec2 bf = p2 / e2 * bays - bid;
                vec2 w = min(bf, 1.0 - bf) * e2 / bays;
                float bar = 1.0 - smoothstep(0.035, 0.035 + px, min(w.x, w.y));
                vec3 r = Hash3(vec3(bid, 5.0));
                emission += ToLinear(base) * vExtra.y * (1.0 - bar) * (0.8 + 0.4 * r.x);
                base = mix(vec3(0.02, 0.03, 0.045), base * 0.25, bar);
                rough = mix(0.06, 0.6, bar);
                metal *= bar;
                n = normalize(n + (1.0 - bar) * 0.012 * (r - 0.5));
            } else if (pattern == 6) {
                float a = p2.x * 2.0 * PI / 0.16;
                float keep = clamp(1.4 - px * 25.0, 0.0, 1.0);
                n = normalize(n + tu * 0.55 * sin(a) * keep);
                base *= 0.88 + 0.12 * cos(a) * keep;
            } else if (pattern == 7) {
                vec2 brick = vec2(0.24, 0.085);
                vec2 p = p2;
                float row = floor(p.y / brick.y);
                p.x += 0.5 * brick.x * mod(row, 2.0);
                vec2 bid = floor(p / brick);
                vec2 bf = fract(p / brick) * brick;
                vec2 w = min(bf, brick - bf);
                float mortar = 1.0 - smoothstep(0.006, 0.006 + max(px, 0.002), min(w.x, w.y));
                mortar *= clamp(1.6 - px * 40.0, 0.25, 1.0);
                base *= 0.72 + 0.5 * Hash3(vec3(bid, 2.0)).x;
                base = mix(base, vec3(0.32, 0.29, 0.27), mortar * 0.8);
                rough = max(rough, 0.8);
                grid = 0.0;
            } else if (pattern == 8) {
                // Herringbone: blocks 0.5 x 0.1 m at right angles, laid at 45 degrees to the room.
                vec2 p = vec2(p2.x + p2.y, p2.y - p2.x) * 0.70710678 / 0.1;
                vec2 g = floor(p);
                float k = mod(g.x - g.y, 10.0);
                bool along = k < 5.0;
                vec2 start = along ? vec2(g.x - k, g.y) : vec2(g.x, g.y - (9.0 - k));
                vec2 bf = p - start;
                vec2 len = along ? vec2(5.0, 1.0) : vec2(1.0, 5.0);
                vec2 w = min(bf, len - bf) * 0.1;
                float gap = (1.0 - smoothstep(0.0015, 0.004 + px, min(w.x, w.y))) * clamp(1.5 - px * 60.0, 0.15, 1.0);
                vec3 r = Hash3(vec3(start, along ? 1.0 : 2.0));
                float grain = Noise((along ? bf * vec2(1.2, 14.0) : bf.yx * vec2(1.2, 14.0)) + r.xy * 50.0);
                base *= (0.76 + 0.4 * r.x) * (0.85 + 0.3 * grain) * (1.0 - 0.7 * gap);
                n = normalize(n + (tu * (r.y - 0.5) + tv * (r.z - 0.5)) * 0.022);
                rough = clamp(rough + 0.12 * (r.y - 0.5) + 0.3 * gap, 0.05, 1.0);
                grid = 0.0;
            }

            float groove = 0.0;
            if (grid > 0.0) {
                vec2 w = foot / size;
                // Each axis fades by itself before its lines get close to the pixels, so no moire.
                vec2 keep = clamp(vec2(1.5) - 3.6 * w, vec2(0.0), vec2(1.0)) * (vec2(0.11) / (vec2(0.11) + w));
                vec2 lip = (1.0 - smoothstep(vec2(0.0), vec2(0.055) + w, min(inCell, 1.0 - inCell))) * keep;
                groove = max(lip.x, lip.y);
                // Rounded cube edges catch the light; each cube also sits a hair out of true.
                vec2 tilt = sign(inCell - 0.5) * lip * 0.38 + (h.xy - 0.5) * 0.05 * grid;
                n = normalize(n + tu * tilt.x + tv * tilt.y);
                base *= (1.0 + (h.z - 0.5) * 0.20 * grid) * (1.0 - 0.30 * groove);
                rough = clamp(rough + (h.x - 0.5) * 0.14 * grid, 0.05, 1.0);
            }

            vec3 albedo = ToLinear(clamp(base, 0.0, 1.0));
            float wet = f.weather.x * vShape.w;
            if (wet > 0.0 && vExtra.y <= 0.0) {
                float up = smoothstep(0.55, 0.9, face.y);
                vec2 w = vWorld.xz / metre;
                float pool = up * smoothstep(1.0 - f.weather.y, 1.0 - f.weather.y + 0.12, Fbm(w * 0.55) * 1.15) * vShape.w;
                float film = wet * mix(0.45, 1.0, up);
                albedo *= mix(1.0, 0.5, film * (1.0 - metal));
                rough = mix(rough, 0.16 + 0.12 * h.y, film * 0.9);
                n = normalize(mix(n, vec3(0.0, 1.0, 0.0), pool * 0.84));
                rough = mix(rough, 0.05, pool);
                if (f.weather.z > 0.0 && up > 0.0) {
                    float near = clamp(1.6 - px * 80.0, 0.0, 1.0);
                    vec2 r = Ripple(w, f.eye.w) * f.weather.z * near * up * (0.25 + 0.75 * pool);
                    n = normalize(n + vec3(r.x, 0.0, r.y) * 0.16);
                }
            }

            // Detail smaller than a pixel becomes roughness instead of sparkle.
            vec3 dnx = dFdx(n), dny = dFdy(n);
            rough = sqrt(clamp(rough * rough + 0.5 * min(0.18, 0.25 * (dot(dnx, dnx) + dot(dny, dny))), 0.0, 1.0));

            if (vExtra.y > 0.0 && pattern != 1 && pattern != 5) emission += albedo * vExtra.y * (1.0 - 0.35 * groove);
            outAlbedo = vec4(sqrt(albedo), metal);
            outNormal = vec4(n, rough);
            outEmission = vec4(emission, 1.0);
            if (hole) discard;
        }
        """;

    /// <summary>Voxel bodies into the same buffers; the vertex stage is the bodies' own, whose volume holds set 0, so the frame block moves to set 1.</summary>
    public static readonly string VoxelFragment = Common.Replace("set = 0, binding = 0", "set = 1, binding = 0", StringComparison.Ordinal) + "\n" + """
        layout(location = 0) in vec3 vColor;
        layout(location = 1) in vec3 vNormal;
        layout(location = 2) in vec3 vWorld;
        layout(location = 3) in vec2 vFace;
        layout(location = 5) in float vBright;
        layout(location = 8) flat in float vShade;
        layout(location = 9) noperspective in float vSunk;
        layout(location = 10) flat in float vWearer;
        layout(set = 2, binding = 0) uniform sampler2D clothDepth;
        layout(set = 2, binding = 1) uniform sampler2D clothWearer;
        layout(location = 0) out vec4 outAlbedo;
        layout(location = 1) out vec4 outNormal;
        layout(location = 2) out vec4 outEmission;

        void main() {
            // A body poking through the cloth it wears: the cloth's outside lies just behind this point of the body. Leave the pixel to the cloth.
            ivec2 at = ivec2(gl_FragCoord.xy);
            if (vSunk > 0.0 && all(lessThan(at, textureSize(clothDepth, 0)))) {
                float cloth = texelFetch(clothDepth, at, 0).r;
                bool mine = abs(texelFetch(clothWearer, at, 0).r - vWearer) < 0.5;
                if (mine && cloth > gl_FragCoord.z && cloth < vSunk) discard;
            }

            vec3 n = normalize(vNormal);
            vec2 w = fwidth(vFace);
            vec2 keep = clamp(vec2(1.5) - 3.2 * w, vec2(0.0), vec2(1.0));
            vec2 lip = (1.0 - smoothstep(vec2(0.0), vec2(0.06) + w, min(vFace, 1.0 - vFace))) * keep;
            vec3 albedo = ToLinear(vColor) * (1.0 - 0.28 * max(lip.x, lip.y)) * vShade;
            float spread = max(vColor.r, max(vColor.g, vColor.b)) - min(vColor.r, min(vColor.g, vColor.b));
            float skin = smoothstep(0.08, 0.25, vColor.r - vColor.b); // skin shines a little; cloth and leather less
            float rough = mix(mix(0.62, 0.42, skin), 0.3, f.weather.x * 0.7);
            // Cells carry a colour and nothing else; the cold greys among them are iron and steel.
            float iron = smoothstep(0.03, 0.05, vColor.b - vColor.r) * smoothstep(0.12, 0.09, spread) * step(vColor.r, 0.84);
            rough = mix(rough, 0.34, iron);
            outAlbedo = vec4(sqrt(albedo), 0.85 * iron);
            outNormal = vec4(n, rough);
            // A bright cell that is also vivid is a plasma blade; a pale one is the white of an eye.
            outEmission = vec4(albedo * vBright * (spread > 0.35 ? 6.0 : 0.25), 1.0);
        }
        """;

    /// <summary>A voxel body's depth for a shadow map: its vertex stage without what only shading needs.</summary>
    public const string VoxelShadowVertex = """
        #version 450
        layout(set = 0, binding = 0) uniform sampler3D volume;
        layout(push_constant) uniform Push { mat4 viewProjection; vec4 cellRow0; vec4 cellRow1; vec4 cellRow2; vec4 style; } pc;
        const ivec3 DIRS[6] = ivec3[](ivec3(1,0,0), ivec3(-1,0,0), ivec3(0,1,0), ivec3(0,-1,0), ivec3(0,0,1), ivec3(0,0,-1));
        const vec3 CORNERS[24] = vec3[](
            vec3(1,0,0), vec3(1,1,0), vec3(1,1,1), vec3(1,0,1),
            vec3(0,0,0), vec3(0,0,1), vec3(0,1,1), vec3(0,1,0),
            vec3(0,1,0), vec3(0,1,1), vec3(1,1,1), vec3(1,1,0),
            vec3(0,0,0), vec3(1,0,0), vec3(1,0,1), vec3(0,0,1),
            vec3(0,0,1), vec3(1,0,1), vec3(1,1,1), vec3(0,1,1),
            vec3(0,0,0), vec3(0,1,0), vec3(1,1,0), vec3(1,0,0));
        const int TRI[6] = int[](0, 1, 2, 0, 2, 3);
        void main() {
            ivec3 size = textureSize(volume, 0);
            int cell = gl_VertexIndex / 36;
            int face = (gl_VertexIndex % 36) / 6;
            ivec3 c = ivec3(cell % size.x, (cell / size.x) % size.y, cell / (size.x * size.y));
            gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
            float filled = texelFetch(volume, c, 0).a;
            if (filled < 0.5) return;
            ivec3 n = c + DIRS[face];
            bool inside = all(greaterThanEqual(n, ivec3(0))) && all(lessThan(n, size));
            if (inside && texelFetch(volume, n, 0).a >= 0.5) return;
            vec4 p = vec4(vec3(c) + CORNERS[face * 4 + TRI[gl_VertexIndex % 6]], 1.0);
            vec3 world = vec3(dot(pc.cellRow0, p), dot(pc.cellRow1, p), dot(pc.cellRow2, p));
            gl_Position = pc.viewProjection * vec4(world, 1.0);
            // Under a cloth (see VoxelVolumeDraw.Under): the body does not shade the cloth it pokes through.
            if (pc.style.z > 0.0 && filled > 0.98 && filled < 0.995) {
                vec4 far = inverse(pc.viewProjection) * vec4(0.0, 0.0, 1.0, 0.0);
                vec3 sight = abs(far.w) > 1e-8 ? world - (far.xyz / far.w) : far.xyz;
                vec4 deeper = pc.viewProjection * vec4(world + (normalize(sight) * pc.style.z), 1.0);
                gl_Position.z = deeper.z / deeper.w * gl_Position.w;
            }
        }
        """;

    /// <summary>Depth only.</summary>
    public const string EmptyFragment = """
        #version 450
        void main() { }
        """;

    /// <summary>One triangle over the whole target.</summary>
    public const string FullscreenVertex = """
        #version 450
        layout(location = 0) out vec2 vUv;
        void main() {
            vUv = vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2);
            gl_Position = vec4(vUv * 2.0 - 1.0, 0.0, 1.0);
        }
        """;
}
