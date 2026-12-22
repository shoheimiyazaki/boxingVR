namespace Aigis.Render.Cinematic;

/// <summary>The full-screen passes: openness, air, light, reflections, the finished picture.</summary>
internal static partial class CinematicShaders
{
    /// <summary>Reading the sky and the shadow maps (bindings 1 and 2).</summary>
    private const string SkyAndShadow = """
        layout(set = 0, binding = 1) uniform sampler2D skyMap;
        layout(set = 0, binding = 2) uniform sampler2DArrayShadow shadowMap;

        vec3 SkyLight(vec3 d, float lod) {
            if (f.skyShape.z < 0.5) return vec3(0.0);
            float azimuth = atan(d.x, -d.z) + f.sky.x;
            float elevation = asin(clamp(d.y, -1.0, 1.0));
            lod = clamp(lod, 0.0, f.skyShape.w - 1.0);
            vec2 uv = vec2(azimuth / (2.0 * PI), (0.5 * PI - elevation) / (2.0 * PI) * f.skyShape.x / f.skyShape.y);
            uv.y = min(uv.y, 1.0 - 0.75 * exp2(lod) / f.skyShape.y);
            return textureLod(skyMap, uv, lod).rgb * f.sky.y;
        }

        vec3 SkyIrradiance(vec3 n) {
            vec3 c = f.sh[0].rgb * 0.282095
                + (f.sh[1].rgb * n.y + f.sh[2].rgb * n.z + f.sh[3].rgb * n.x) * 0.488603
                + (f.sh[4].rgb * n.x * n.y + f.sh[5].rgb * n.y * n.z + f.sh[7].rgb * n.x * n.z) * 1.092548
                + f.sh[6].rgb * 0.315392 * (3.0 * n.z * n.z - 1.0)
                + f.sh[8].rgb * 0.546274 * (n.x * n.x - n.y * n.y);
            return max(c, 0.0) * f.sky.y;
        }

        // Where p falls in a shadow map: uv and depth, w = 0 when it falls outside.
        vec4 ShadowPlace(int layer, vec3 p) {
            vec4 c = f.shadow[layer] * vec4(p, 1.0);
            if (c.w <= 0.0) return vec4(0.0);
            vec3 q = c.xyz / c.w;
            vec2 uv = q.xy * 0.5 + 0.5;
            bool outside = any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0))) || q.z >= 1.0;
            return vec4(uv, q.z, outside ? 0.0 : 1.0);
        }

        // One tap: 1 lit, 0 in shadow, 1 outside the map.
        float ShadowTap(int layer, vec3 p) {
            vec4 s = ShadowPlace(layer, p);
            return s.w < 0.5 ? 1.0 : texture(shadowMap, vec4(s.xy, float(layer), s.z));
        }

        float ShadowSoft(int layer, vec3 p, vec3 n, float ndl, float softness, float turn) {
            // Off the surface by about a texel, more where the light grazes: no acne, no detached shadow.
            float scale = length(vec3(f.shadow[layer][0][0], f.shadow[layer][1][0], f.shadow[layer][2][0]));
            float w = max((f.shadow[layer] * vec4(p, 1.0)).w, 1e-4);
            float texel = 2.0 * f.sunColor.w * w / max(scale, 1e-6);
            vec4 s = ShadowPlace(layer, p + n * texel * (1.0 + 1.5 * (1.0 - ndl)) * max(softness, 1.0));
            if (s.w < 0.5) return 1.0;
            float sum = 0.0;
            vec2 k = vec2(cos(turn), sin(turn));
            for (int i = 0; i < 12; i++) {
                float r = sqrt((float(i) + 0.5) / 12.0) * softness;
                float a = float(i) * 2.399963;
                vec2 o = vec2(cos(a), sin(a)) * r;
                o = vec2(o.x * k.x - o.y * k.y, o.x * k.y + o.y * k.x) * f.sunColor.w;
                sum += texture(shadowMap, vec4(s.xy + o, float(layer), s.z - 0.00004));
            }
            return sum / 12.0;
        }

        // How much of the sky stands open above a point: 1 in the open, 0 deep under a roof (the map rain falls by, tapped over a wide ring).
        float OpenSky(vec3 p, vec3 n, float turn) {
            float metre = 1.0 / f.scatter.w;
            float sum = 0.0;
            for (int i = 0; i < 8; i++) {
                float a = turn + float(i) * 2.399963;
                float r = sqrt((float(i) + 0.5) / 8.0) * 1.8 * metre;
                sum += ShadowTap(1, p + n * 0.06 * metre + vec3(cos(a) * r, 0.05 * metre, sin(a) * r));
            }
            return sum / 8.0;
        }
        """;

    /// <summary>The picture's buffers and how a position is rebuilt from them (bindings 4 to 7).</summary>
    private const string Buffers = """
        layout(set = 0, binding = 4) uniform sampler2D albedoMap;
        layout(set = 0, binding = 5) uniform sampler2D normalMap;
        layout(set = 0, binding = 6) uniform sampler2D emissionMap;
        layout(set = 0, binding = 7) uniform sampler2D depthMap;
        layout(location = 0) in vec2 vUv;

        const float FAR = 1e6;
        float DistanceAt(float depth) { return depth >= 1.0 ? FAR : f.depthRange.y / (depth - f.depthRange.x); }
        vec3 RayAt(vec2 uv) { return f.rayOrigin.xyz + f.rayRight.xyz * uv.x + f.rayDown.xyz * uv.y; }
        vec3 WorldAt(vec2 uv, float depth) { return f.eye.xyz + RayAt(uv) * DistanceAt(depth); }
        """;

    private const string Brdf = """
        float Ggx(float ndh, float a) { float a2 = a * a; float d = ndh * ndh * (a2 - 1.0) + 1.0; return a2 / max(d * d, 1e-7); }
        float Visibility(float ndl, float ndv, float a) {
            float k = a * 0.5;
            return 0.25 / max((ndl * (1.0 - k) + k) * (ndv * (1.0 - k) + k), 1e-4);
        }
        vec3 Fresnel(vec3 f0, float c) { return f0 + (1.0 - f0) * pow(clamp(1.0 - c, 0.0, 1.0), 5.0); }
        """;

    /// <summary>Half size: how open each point is to its surroundings (r).</summary>
    public const string OcclusionFragment = Common + "\n" + Buffers + "\n" + """
        layout(location = 0) out vec4 outColor;

        void main() {
            float depth = texture(depthMap, vUv).r;
            if (depth >= 1.0) { outColor = vec4(1.0); return; }
            vec3 p = WorldAt(vUv, depth);
            vec3 n = normalize(texture(normalMap, vUv).xyz);
            float dist = DistanceAt(depth);
            float radius = 0.75 / f.scatter.w;
            float reach = clamp(radius * 0.5 * f.depthRange.z / dist, 6.0 * f.target.w, 0.28);
            float turn = Dither(gl_FragCoord.xy) * 2.0 * PI;
            float start = Dither(gl_FragCoord.yx + 17.0);
            float closed = 0.0;
            const int COUNT = 14;
            for (int i = 0; i < COUNT; i++) {
                float r = (float(i) + start) / float(COUNT);
                float a = turn + float(i) * 2.399963;
                vec2 uv = vUv + vec2(cos(a) * f.target.y * f.target.z, sin(a)) * reach * r * r;
                if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) continue;
                vec3 v = WorldAt(uv, texture(depthMap, uv).r) - p;
                float l2 = dot(v, v);
                float near = clamp(1.0 - l2 / (radius * radius), 0.0, 1.0);
                closed += clamp(dot(v, n) / sqrt(l2 + 1e-10) - 0.08, 0.0, 1.0) * near;
            }
            outColor = vec4(clamp(1.0 - 2.1 * closed / float(COUNT), 0.0, 1.0));
        }
        """;

    /// <summary>Half size: light caught by the air between the eye and the scene.</summary>
    public const string ScatterFragment = Common + "\n" + SkyAndShadow + "\n" + Buffers + "\n" + """
        layout(location = 0) out vec4 outColor;

        float Phase(float c) {
            float g = f.scatter.z;
            return (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * c, 1e-3), 1.5) * 0.25;
        }

        void main() {
            outColor = vec4(0.0, 0.0, 0.0, 1.0);
            if (f.fog.x <= 0.0) return;
            vec3 ray = RayAt(vUv);
            float stretch = length(ray);
            ray /= stretch;
            float full = DistanceAt(texture(depthMap, vUv).r) * stretch;
            float m = f.scatter.w; // metres per drawn unit
            float reach = min(full, f.fogTint.w);
            float jitter = Dither(gl_FragCoord.xy);
            vec3 sum = vec3(0.0);
            const int STEPS = 28;
            float dt = reach / float(STEPS);
            float sunPhase = Phase(dot(ray, f.sunDirection.xyz));
            int count = int(f.counts.x);
            for (int i = 0; i < STEPS; i++) {
                float t = (float(i) + jitter) * dt;
                vec3 p = f.eye.xyz + ray * t;
                float density = f.fog.x * exp(-max(p.y - f.fog.z, 0.0) * m * f.fog.y);
                density *= 0.55 + 0.9 * Noise(p.xz * m * 0.45 + vec2(f.eye.w * 0.12, p.y * m * 0.8));
                float seen = exp(-f.fog.x * 0.5 * t * m);
                vec3 light = vec3(0.0);
                if (f.scatter.x > 0.0) light += f.sunColor.rgb * (sunPhase * f.scatter.x * ShadowTap(0, p));
                for (int k = 0; k < count; k++) {
                    if (f.lights[k].cone.w < 0.5) continue; // points are done exactly below
                    vec3 to = f.lights[k].positionRange.xyz - p;
                    float l = length(to);
                    float range = f.lights[k].positionRange.w;
                    if (l >= range) continue;
                    to /= l;
                    float cone = smoothstep(f.lights[k].direction.w, f.lights[k].cone.x, dot(-to, f.lights[k].direction.xyz));
                    if (cone <= 0.0) continue;
                    float window = clamp(1.0 - pow(l / range, 4.0), 0.0, 1.0);
                    float lm = max(l * m, 0.35);
                    float e = window * window / (lm * lm);
                    int layer = int(f.lights[k].cone.y);
                    if (layer >= 0) e *= ShadowTap(layer, p);
                    light += f.lights[k].color.rgb * (e * cone * f.lights[k].color.w * f.scatter.y * Phase(dot(ray, to)));
                }
                sum += light * (density * seen * dt * m);
            }

            // A point light beside a clear ray: the integral of 1 / d^2 has a closed form.
            for (int k = 0; k < count; k++) {
                if (f.lights[k].cone.w > 0.5 || f.lights[k].color.w <= 0.0) continue;
                vec3 to = f.lights[k].positionRange.xyz - f.eye.xyz;
                float b = dot(to, ray);
                float off = sqrt(max(dot(to, to) - b * b, 0.0));
                float range = f.lights[k].positionRange.w;
                if (off >= range) continue;
                float hm = max(off * m, 0.06);
                float integral = (atan((min(full, b + range) - b) * m / hm) - atan((max(0.0, b - range) - b) * m / hm)) / hm;
                float fade = 1.0 - off / range;
                float at = f.eye.y + ray.y * clamp(b, 0.0, full);
                float density = f.fog.x * exp(-max(at - f.fog.z, 0.0) * m * f.fog.y);
                sum += f.lights[k].color.rgb * (max(integral, 0.0) * fade * fade * density * 0.25 * f.lights[k].color.w * f.scatter.y);
            }
            outColor = vec4(min(sum, vec3(60.0)), 1.0);
        }
        """;

    /// <summary>Everything the scene's lights do to its surfaces, except mirror reflections of the scene itself.</summary>
    public const string LightingFragment = Common + "\n" + SkyAndShadow + "\n" + Buffers + "\n" + Brdf + "\n" + """
        layout(set = 0, binding = 8) uniform sampler2D occlusionMap;
        layout(location = 0) out vec4 outColor;

        // The half-size neighbours that lie on the same surface.
        float Openness(float distance0) {
            vec2 texel = 1.0 / vec2(textureSize(occlusionMap, 0));
            float sum = 0.0;
            float weight = 0.0;
            for (int y = -2; y <= 1; y++) for (int x = -2; x <= 1; x++) {
                vec2 uv = vUv + (vec2(x, y) + 0.5) * texel;
                float w = exp(-abs(DistanceAt(texture(depthMap, uv).r) - distance0) / distance0 * 60.0) + 1e-4;
                sum += texture(occlusionMap, uv).r * w;
                weight += w;
            }
            return sum / weight;
        }

        void main() {
            ivec2 at = ivec2(gl_FragCoord.xy);
            float depth = texelFetch(depthMap, at, 0).r;
            if (depth >= 1.0) { outColor = vec4(0.0); return; }
            vec4 a = texelFetch(albedoMap, at, 0);
            vec4 nr = texelFetch(normalMap, at, 0);
            vec3 albedo = a.rgb * a.rgb;
            vec3 n = normalize(nr.xyz);
            float rough = clamp(nr.w, 0.045, 1.0);
            vec3 p = WorldAt(vUv, depth);
            vec3 v = normalize(f.eye.xyz - p);
            float ndv = max(dot(n, v), 1e-3);
            float alpha = rough * rough;
            vec3 f0 = mix(vec3(0.04), albedo, a.a);
            vec3 diffuse = albedo * (1.0 - a.a);
            float open = Openness(DistanceAt(depth));
            float m = f.scatter.w;

            vec3 lit = texelFetch(emissionMap, at, 0).rgb;
            // Ambient: the sky's own light, and what the place bounces about. Bright paint bounces light inside its own corners.
            float turn = Dither(gl_FragCoord.xy) * 2.0 * PI;
            vec3 ambient = SkyIrradiance(n) * f.ambient.w * mix(0.5, 1.0, OpenSky(p, n, turn)) + f.ambient.rgb * (0.75 + 0.25 * n.y);
            lit += diffuse * ambient * pow(vec3(max(open, 1e-3)), 1.0 - 0.45 * sqrt(clamp(diffuse, 0.0, 1.0)));

            float ndl = dot(n, f.sunDirection.xyz);
            if (ndl > 0.0 && Luma(f.sunColor.rgb) > 0.0) {
                float s = ShadowSoft(0, p, n, ndl, f.sunDirection.w, turn);
                vec3 h = normalize(v + f.sunDirection.xyz);
                vec3 spec = Fresnel(f0, dot(v, h)) * (Ggx(max(dot(n, h), 0.0), alpha) * Visibility(ndl, ndv, alpha));
                lit += (diffuse + min(spec, vec3(40.0))) * f.sunColor.rgb * (ndl * s);
            }

            int count = int(f.counts.x);
            float micro = mix(open, 1.0, 0.35);
            for (int k = 0; k < count; k++) {
                vec3 to = f.lights[k].positionRange.xyz - p;
                float l = length(to);
                float range = f.lights[k].positionRange.w;
                if (l >= range) continue;
                to /= max(l, 1e-6);
                float c = dot(n, to);
                float radius = f.lights[k].cone.z;
                float wrap = clamp(radius / max(l, 1e-5), 0.0, 0.5); // a lamp with size still reaches just past the edge
                float facing = clamp((c + wrap) / (1.0 + wrap), 0.0, 1.0);
                if (facing <= 0.0) continue;
                float window = clamp(1.0 - pow(l / range, 4.0), 0.0, 1.0);
                float lm = max(l, radius) * m;
                float e = window * window / max(lm * lm, 0.01);
                if (f.lights[k].cone.w > 0.5) {
                    float cone = smoothstep(f.lights[k].direction.w, f.lights[k].cone.x, dot(-to, f.lights[k].direction.xyz));
                    if (cone <= 0.0) continue;
                    e *= cone;
                    int layer = int(f.lights[k].cone.y);
                    if (layer >= 0) e *= ShadowSoft(layer, p, n, max(c, 0.0), 2.2, turn);
                }
                vec3 h = normalize(v + to);
                float wide = clamp(alpha + 0.5 * radius / max(l, 1e-5), 0.0, 1.0);
                float norm = alpha / wide;
                vec3 spec = Fresnel(f0, max(dot(v, h), 0.0)) * (Ggx(max(dot(n, h), 0.0), wide) * norm * norm * Visibility(max(c, 1e-3), ndv, wide));
                lit += (diffuse * facing + min(spec, vec3(40.0)) * max(c, 0.0)) * f.lights[k].color.rgb * (e * micro);
            }
            outColor = vec4(min(lit, vec3(400.0)), 1.0);
        }
        """;

    /// <summary>Half size, two pictures: what each glossy point mirrors of the scene (a = how sure), and light its neighbours throw on it.</summary>
    public const string ReflectionFragment = Common + "\n" + Buffers + "\n" + """
        layout(set = 0, binding = 9) uniform sampler2D litMap;
        layout(location = 0) out vec4 outMirror;
        layout(location = 1) out vec4 outBounce;

        // Walks the reflected ray over the depth picture.
        vec4 Mirror(vec3 p, vec3 r, float noise) {
            float metre = 1.0 / f.scatter.w;
            float stride = 0.05 * metre;
            float t = stride * noise;
            vec3 previous = p;
            for (int i = 0; i < 40; i++) {
                t += stride;
                vec3 q = p + r * t;
                vec4 c = f.viewProjection * vec4(q, 1.0);
                if (c.w <= 0.0) break;
                vec2 uv = c.xy / c.w * 0.5 + 0.5;
                if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) break;
                float gap = c.w - DistanceAt(texture(depthMap, uv).r);
                if (gap > 0.0 && gap < stride * 1.6 + 0.12 * metre) {
                    vec3 lo = previous, hi = q;
                    for (int j = 0; j < 5; j++) {
                        vec3 mid = 0.5 * (lo + hi);
                        vec4 cm = f.viewProjection * vec4(mid, 1.0);
                        vec2 um = cm.xy / cm.w * 0.5 + 0.5;
                        if (cm.w > DistanceAt(texture(depthMap, um).r)) { hi = mid; uv = um; } else lo = mid;
                    }
                    vec2 edge = smoothstep(vec2(0.0), vec2(0.08), uv) * smoothstep(vec2(0.0), vec2(0.08), 1.0 - uv);
                    float front = smoothstep(0.15, -0.05, dot(texture(normalMap, uv).xyz, r)); // the far side of a thing was never drawn
                    return vec4(min(textureLod(litMap, uv, 0.0).rgb, vec3(24.0)), edge.x * edge.y * front);
                }
                previous = q;
                stride *= 1.10;
            }
            return vec4(0.0);
        }

        void main() {
            outMirror = vec4(0.0);
            outBounce = vec4(0.0);
            float depth = texture(depthMap, vUv).r;
            if (depth >= 1.0) return;
            vec4 nr = texture(normalMap, vUv);
            vec3 n = normalize(nr.xyz);
            float rough = nr.w;
            vec3 p = WorldAt(vUv, depth);
            vec3 v = normalize(f.eye.xyz - p);
            float dist = DistanceAt(depth);

            // One bounce: neighbours' light, by how squarely the two faces see each other.
            float radius = 1.4 / f.scatter.w;
            float reach = clamp(radius * 0.5 * f.depthRange.z / dist, 8.0 * f.target.w, 0.35);
            float turn = Dither(gl_FragCoord.xy + 5.0) * 2.0 * PI;
            float start = Dither(gl_FragCoord.yx + 31.0);
            vec3 bounce = vec3(0.0);
            const int COUNT = 12;
            for (int i = 0; i < COUNT; i++) {
                float r = (float(i) + start) / float(COUNT);
                float a = turn + float(i) * 2.399963;
                vec2 uv = vUv + vec2(cos(a) * f.target.y * f.target.z, sin(a)) * reach * r;
                if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) continue;
                vec3 to = WorldAt(uv, texture(depthMap, uv).r) - p;
                float l2 = dot(to, to);
                to /= sqrt(l2 + 1e-10);
                float near = clamp(1.0 - l2 / (radius * radius), 0.0, 1.0);
                float gives = clamp(dot(to, n), 0.0, 1.0) * clamp(0.2 - dot(texture(normalMap, uv).xyz, to), 0.0, 1.0) * near;
                bounce += min(textureLod(litMap, uv, 0.0).rgb, vec3(4.0)) * gives;
            }
            outBounce = vec4(bounce / float(COUNT), 1.0);

            if (rough > 0.62) return;
            float alpha = rough * rough;
            vec3 t1 = normalize(abs(n.y) < 0.9 ? cross(n, vec3(0.0, 1.0, 0.0)) : cross(n, vec3(1.0, 0.0, 0.0)));
            vec3 t2 = cross(n, t1);
            vec4 sum = vec4(0.0);
            const int RAYS = 4;
            for (int i = 0; i < RAYS; i++) {
                float u = (float(i) + Dither(gl_FragCoord.xy + float(i) * vec2(47.0, 17.0))) / float(RAYS);
                float w = Dither(gl_FragCoord.yx + float(i) * vec2(23.0, 71.0));
                // A half vector from the highlight's own shape, so rough water smears a lamp into a tall streak.
                float ct = sqrt((1.0 - 0.9 * u) / (1.0 + (alpha * alpha - 1.0) * 0.9 * u));
                float st = sqrt(max(1.0 - ct * ct, 0.0));
                float ph = 2.0 * PI * w;
                vec3 h = normalize(t1 * (cos(ph) * st) + t2 * (sin(ph) * st) + n * ct);
                vec3 r = reflect(-v, h);
                if (dot(r, n) <= 0.0) r = reflect(-v, n);
                vec4 s = Mirror(p + n * 0.006 / f.scatter.w, r, w);
                s.rgb /= 1.0 + 0.12 * Luma(s.rgb); // one bright hit must not become a white speck
                sum += vec4(s.rgb * s.a, s.a);
            }
            outMirror = sum / float(RAYS);
        }
        """;

    /// <summary>The lit scene plus what mirrors in it, seen through the air, with the sky behind and rain in front.</summary>
    public const string CompositeFragment = Common + "\n" + SkyAndShadow + "\n" + Buffers + "\n" + """
        layout(set = 0, binding = 8) uniform sampler2D occlusionMap;
        layout(set = 0, binding = 9) uniform sampler2D litMap;
        layout(set = 0, binding = 10) uniform sampler2D scatterMap;
        layout(set = 0, binding = 11) uniform sampler2D mirrorMap;
        layout(set = 0, binding = 12) uniform sampler2D bounceMap;
        layout(location = 0) out vec4 outColor;

        // The sky as squares, so a world built of cubes stands under a sky of the same kind.
        vec3 Background(vec3 d) {
            float cell = f.sky.z;
            if (cell > 0.0) {
                float az = atan(d.x, -d.z), el = asin(clamp(d.y, -1.0, 1.0));
                float ring = (floor(el / cell) + 0.5) * cell;
                float w = cell / max(cos(ring), 0.15);
                az = (floor(az / w) + 0.5) * w;
                vec3 q = vec3(sin(az) * cos(ring), sin(ring), -cos(az) * cos(ring));
                return mix(SkyLight(d, 0.0), SkyLight(q, 1.0), 0.8) * (0.975 + 0.05 * Hash1(vec2(az, ring) * 91.0));
            }
            return SkyLight(d, 0.0);
        }

        float Rain(vec3 ray, float limit) {
            float metre = 1.0 / f.scatter.w;
            float m = f.scatter.w;
            float sum = 0.0;
            const float DIST[7] = float[](1.3, 2.2, 3.6, 5.6, 8.5, 13.0, 19.0);
            // Sheets of drops, upright, facing the way the picture looks.
            vec3 fwd = normalize(vec3(f.forward.x, 0.0, f.forward.z) + vec3(1e-5, 0.0, 0.0));
            vec3 right = vec3(-fwd.z, 0.0, fwd.x);
            float along = dot(ray, fwd);
            if (along < 0.1) return 0.0;
            for (int k = 0; k < 7; k++) {
                float t = DIST[k] * metre / along;
                if (t > limit) break;
                vec3 p = f.eye.xyz + ray * t;
                if (ShadowTap(1, p) < 0.5) continue; // under a roof
                float x = dot(p, right) * m + p.y * m * f.highlightTint.w + float(k) * 3.31;
                const float width = 0.028;
                float column = floor(x / width);
                vec3 h = Hash3(vec3(column, float(k), 4.0));
                float y = p.y * m + f.eye.w * (8.5 + 2.5 * h.x) + h.y * 40.0;
                float len = 0.9 + 0.5 * h.z;
                float drop = floor(y / len);
                vec3 g = Hash3(vec3(column, drop, float(k) + 9.0));
                if (g.x > f.weather.w * 0.55) continue;
                float fy = y / len - drop;
                float streak = smoothstep(0.0, 0.12, fy) * smoothstep(0.42 + 0.2 * g.y, 0.12, fy);
                float pixel = DIST[k] * 2.0 * f.target.w / f.depthRange.z;
                float thick = max(0.0016, 0.6 * pixel);
                float across = 1.0 - smoothstep(thick * 0.4, thick, abs((fract(x / width) - 0.3 - 0.4 * g.z) * width));
                sum += streak * across * min(1.0, 0.0016 / thick + 0.25) * 0.75;
            }
            return sum;
        }

        void main() {
            ivec2 at = ivec2(gl_FragCoord.xy);
            float depth = texelFetch(depthMap, at, 0).r;
            vec3 ray = RayAt(vUv);
            float stretch = length(ray);
            ray /= stretch;
            float m = f.scatter.w;
            float mips = f.skyShape.w;
            vec3 color;
            float dist;
            if (depth >= 1.0) {
                color = Background(ray);
                dist = 3000.0 / m;
            } else {
                float deep = DistanceAt(depth);
                dist = deep * stretch;
                color = texelFetch(litMap, at, 0).rgb;
                vec4 a = texelFetch(albedoMap, at, 0);
                vec4 nr = texelFetch(normalMap, at, 0);
                vec3 albedo = a.rgb * a.rgb;
                vec3 n = normalize(nr.xyz);
                float rough = nr.w;
                float ndv = max(dot(n, -ray), 1e-3);
                vec3 f0 = mix(vec3(0.04), albedo, a.a);
                // Karis' fit of the split-sum table.
                vec4 r4 = rough * vec4(-1.0, -0.0275, -0.572, 0.022) + vec4(1.0, 0.0425, 1.04, -0.04);
                float a004 = min(r4.x * r4.x, exp2(-9.28 * ndv)) * r4.x + r4.y;
                vec2 ab = vec2(-1.04, 1.04) * a004 + r4.zw;

                // The half-size pictures, from neighbours on the same surface.
                vec2 texel = 1.0 / vec2(textureSize(mirrorMap, 0));
                vec4 mirror = vec4(0.0);
                vec3 bounce = vec3(0.0);
                float open = 0.0;
                float weight = 0.0;
                for (int y = -2; y <= 1; y++) for (int x = -2; x <= 1; x++) {
                    vec2 uv = vUv + (vec2(x, y) + 0.5) * texel;
                    float w = exp(-abs(DistanceAt(texture(depthMap, uv).r) - deep) / deep * 60.0);
                    w *= pow(max(dot(n, texture(normalMap, uv).xyz), 0.0), 8.0) + 0.002;
                    mirror += texture(mirrorMap, uv) * w;
                    bounce += texture(bounceMap, uv).rgb * w;
                    open += texture(occlusionMap, uv).r * w;
                    weight += w;
                }
                mirror /= weight;
                bounce /= weight;
                open /= weight;
                color += albedo * (1.0 - a.a) * bounce * 2.4;

                vec3 r = reflect(ray, n);
                vec3 env = SkyLight(vec3(r.x, abs(r.y) * 0.98 + 0.01, r.z), clamp(rough * 1.3, 0.0, 1.0) * (mips - 2.0)) * f.sky.w;
                vec3 p = f.eye.xyz + ray * dist;
                env = env * mix(0.22, 1.0, OpenSky(p, n, Dither(gl_FragCoord.xy) * 2.0 * PI)) + f.ambient.rgb * 0.8;
                env *= mix(open, 1.0, 0.25);
                float gloss = 1.0 - smoothstep(0.42, 0.62, rough);
                env = mix(env, env * (1.0 - mirror.a) + mirror.rgb * 1.15, gloss);
                color += env * (f0 * ab.x + ab.y);
            }

            // The air: its colour is the sky behind it, blurred, so far things sink into their own horizon.
            if (f.fog.x > 0.0) {
                float dm = dist * m;
                float k = f.fog.y;
                float fall = ray.y * k;
                float path = abs(fall) > 1e-5 ? (1.0 - exp(-clamp(fall * dm, -40.0, 40.0))) / fall : dm;
                float amount = f.fog.x * exp(-clamp((f.eye.y - f.fog.z) * m * k, -6.0, 40.0)) * path;
                float t = max(exp(-max(amount, 0.0)), 1.0 - f.fog.w);
                vec3 air = SkyLight(normalize(vec3(ray.x, max(ray.y, 0.0) * 0.6 + 0.06, ray.z)), mips - 5.0) * f.ambient.w + f.ambient.rgb;
                color = mix(air * f.fogTint.rgb, color, t);
                vec2 texel = 1.0 / vec2(textureSize(scatterMap, 0));
                vec3 glow = vec3(0.0);
                for (int y = -2; y <= 1; y++) for (int x = -2; x <= 1; x++) glow += texture(scatterMap, vUv + (vec2(x, y) + 0.5) * texel).rgb;
                color += glow / 16.0;
            }

            if (f.weather.w > 0.0) {
                vec3 behind = SkyLight(normalize(vec3(ray.x, 0.35, ray.z)), mips - 3.0);
                color += Rain(ray, dist) * (behind * 0.55 + color * 0.35 + vec3(0.02));
            }
            outColor = vec4(min(max(color, 0.0), vec3(200.0)), 1.0);
        }
        """;

    /// <summary>Glow, one step down: thirteen taps; the first step also tames single bright pixels.</summary>
    public const string BloomDownFragment = """
        #version 450
        layout(set = 0, binding = 0) uniform sampler2D source;
        layout(push_constant) uniform Push { vec4 texel; } pc; // 1/w, 1/h, 1 on the first step
        layout(location = 0) in vec2 vUv;
        layout(location = 0) out vec4 outColor;
        vec3 S(float x, float y) {
            vec3 c = texture(source, vUv + vec2(x, y) * pc.texel.xy).rgb;
            return pc.texel.z > 0.5 ? c / (1.0 + 0.08 * max(c.r, max(c.g, c.b))) : c;
        }
        void main() {
            vec3 c = S(0, 0) * 0.125;
            c += (S(-1, -1) + S(1, -1) + S(-1, 1) + S(1, 1)) * 0.125;
            c += (S(-2, 0) + S(2, 0) + S(0, -2) + S(0, 2)) * 0.0625;
            c += (S(-2, -2) + S(2, -2) + S(-2, 2) + S(2, 2)) * 0.03125;
            outColor = vec4(c, 1.0);
        }
        """;

    /// <summary>Glow, one step up: a tent, mixed into the level above by its alpha.</summary>
    public const string BloomUpFragment = """
        #version 450
        layout(set = 0, binding = 0) uniform sampler2D source;
        layout(push_constant) uniform Push { vec4 texel; } pc; // 1/w, 1/h, _, weight
        layout(location = 0) in vec2 vUv;
        layout(location = 0) out vec4 outColor;
        vec3 S(float x, float y) { return texture(source, vUv + vec2(x, y) * pc.texel.xy).rgb; }
        void main() {
            vec3 c = 4.0 * S(0, 0) + 2.0 * (S(-1, 0) + S(1, 0) + S(0, -1) + S(0, 1)) + S(-1, -1) + S(1, -1) + S(-1, 1) + S(1, 1);
            outColor = vec4(c / 16.0, pc.texel.w);
        }
        """;

    /// <summary>Linear light to the display's picture: glow, exposure, grade, curve.</summary>
    public const string GradeFragment = Common + "\n" + """
        layout(set = 0, binding = 13) uniform sampler2D compositeMap;
        layout(set = 0, binding = 14) uniform sampler2D bloomMap;
        layout(location = 0) in vec2 vUv;
        layout(location = 0) out vec4 outColor;

        // Hill's fit of the ACES film curve: bright lamps go white through their own colour instead of clipping to it.
        vec3 Film(vec3 c) {
            c = mat3(0.59719, 0.07600, 0.02840, 0.35458, 0.90834, 0.13383, 0.04823, 0.01566, 0.83777) * c;
            c = (c * (c + 0.0245786) - 0.000090537) / (c * (0.983729 * c + 0.4329510) + 0.238081);
            return clamp(mat3(1.60475, -0.10208, -0.00327, -0.53108, 1.10813, -0.07276, -0.07367, -0.00605, 1.07602) * c, 0.0, 1.0);
        }

        void main() {
            vec3 c = mix(texture(compositeMap, vUv).rgb, texture(bloomMap, vUv).rgb, f.shadowTint.w);
            c *= f.grade.x * 1.6;
            c *= vec3(1.0 + 0.18 * f.grade.w, 1.0, 1.0 - 0.18 * f.grade.w);
            float y = Luma(c);
            c *= mix(f.shadowTint.rgb, f.highlightTint.rgb, smoothstep(0.02, 0.9, y));
            c = max(mix(vec3(Luma(c)), c, f.grade.z), 0.0);
            c = 0.18 * pow(c / 0.18, vec3(f.grade.y));
            outColor = vec4(ToDisplay(Film(c)), 1.0);
        }
        """;

    /// <summary>
    /// Writes the finished picture, its edges smoothed, into the renderer's own scene pass, with its depth, so what that pass draws
    /// afterwards (particles, stains, lines) is hidden by it as by an ordinary scene.
    /// </summary>
    public const string ResolveFragment = Common + "\n" + """
        layout(set = 0, binding = 7) uniform sampler2D depthMap;
        layout(set = 0, binding = 15) uniform sampler2D displayMap;
        layout(location = 0) in vec2 vUv;
        layout(location = 0) out vec4 outColor;

        vec3 At(vec2 uv) { return texture(displayMap, uv).rgb; }

        void main() {
            vec2 t = f.target.zw;
            vec3 c = At(vUv);
            float lm = Luma(c);
            float nw = Luma(At(vUv + vec2(-1, -1) * t)), ne = Luma(At(vUv + vec2(1, -1) * t));
            float sw = Luma(At(vUv + vec2(-1, 1) * t)), se = Luma(At(vUv + vec2(1, 1) * t));
            float lo = min(lm, min(min(nw, ne), min(sw, se)));
            float hi = max(lm, max(max(nw, ne), max(sw, se)));
            if (f.counts.y > 1.2) {
                // Supersampled: average the samples this pixel covers.
                vec2 o = 0.25 * f.counts.y * t;
                c = 0.25 * (At(vUv + vec2(-o.x, -o.y)) + At(vUv + vec2(o.x, -o.y)) + At(vUv + vec2(-o.x, o.y)) + At(vUv + o));
            } else if (hi - lo > max(0.03, hi * 0.10)) {
                // FXAA: blur along the edge.
                vec2 d = vec2(-((nw + ne) - (sw + se)), (nw + sw) - (ne + se));
                float reduce = max((nw + ne + sw + se) * 0.03125, 0.0078125);
                d = clamp(d / (min(abs(d.x), abs(d.y)) + reduce), vec2(-8.0), vec2(8.0)) * t;
                vec3 a = 0.5 * (At(vUv + d * (1.0 / 3.0 - 0.5)) + At(vUv + d * (2.0 / 3.0 - 0.5)));
                vec3 b = 0.5 * a + 0.25 * (At(vUv - 0.5 * d) + At(vUv + 0.5 * d));
                float lb = Luma(b);
                c = lb < lo || lb > hi ? a : b;
            }
            c += (Dither(gl_FragCoord.xy) - 0.5) / 255.0;
            outColor = vec4(c, 1.0);
            gl_FragDepth = texture(depthMap, vUv).r;
        }
        """;
}
