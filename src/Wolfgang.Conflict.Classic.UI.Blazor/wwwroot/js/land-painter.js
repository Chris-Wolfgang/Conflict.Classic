// Paints the land of a map as one aerial picture: coasts, forests, mountains,
// dunes and bridges, lit by one sun from the upper left. HexBoardSvg.razor shows
// the picture under the units. Nothing is drawn here while the game is played:
// the picture is made once for a map and then only scaled.
//
// The graphics card does the work in three steps, each one a small program:
//   1. outline: how far every spot is from the sea, a forest, a mountain and so on;
//   2. surface: the height and the color of every spot, trees included;
//   3. view:    light and shadow, seen from above at a slant.
// Lengths are in board units, as in HexLayout.cs: a hex is 60 wide.
window.conflictLandPainter = (() => {
    // Shared by the three programs. The map is a small texture with one pixel
    // for each hex: kind of ground, kind of building, direction of a bridge.
    const common = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;

const float ROW = 51.9615242;   // from a hex to the one below it
const int SEA = 1, PLAINS = 2, FOREST = 3, MOUNTAIN = 4, SHOAL = 5, BARREN = 6, BRIDGE = 7, REEF = 8;
const float MOST = 30.0;        // the height that is stored as 1

uniform sampler2D map;
uniform sampler2D dice;         // random numbers
uniform vec2 board;             // size of the board in units
uniform float scale;            // pixels for a unit

vec2 centerOf(ivec2 hex) { return vec2(30.0 + 45.0 * float(hex.x), 30.0 + ROW * (float(hex.y) + 0.5 * float(hex.x))); }

ivec2 hexAt(vec2 p)
{
    float q = (p.x - 30.0) / 45.0;
    float r = (p.y - 30.0) / ROW - 0.5 * q;
    vec3 exact = vec3(q, r, -q - r);
    vec3 whole = floor(exact + 0.5);
    vec3 off = abs(whole - exact);
    if (off.x > off.y && off.x > off.z) { whole.x = -whole.y - whole.z; }
    else if (off.y > off.z) { whole.y = -whole.x - whole.z; }
    return ivec2(whole.xy);
}

// x = kind of ground (0 off the map), y = kind of building, z = direction of a bridge.
ivec3 tileAt(ivec2 hex)
{
    ivec2 size = textureSize(map, 0);
    ivec2 at = ivec2(hex.x, hex.y + (hex.x >> 1));
    if (at.x < 0 || at.y < 0 || at.x >= size.x || at.y >= size.y) { return ivec3(0); }
    return ivec3(texelFetch(map, at, 0).xyz * 255.0 + 0.5);
}

// Two random numbers from 0 to 1 that belong to a cell of a grid.
vec2 chance(ivec2 cell, int seed) { return texelFetch(dice, (cell + ivec2(seed * 37, seed * 91)) & 255, 0).xw; }

float ripple(vec2 p, int seed)
{
    vec2 cell = floor(p);
    vec2 f = p - cell;
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec4 angle = 6.2831853 * texelFetch(dice, (ivec2(cell) + ivec2(seed * 37, seed * 91)) & 255, 0);    // of the four corners
    vec4 v = cos(angle) * vec4(f.x, f.x - 1.0, f.x, f.x - 1.0) + sin(angle) * vec4(f.y, f.y, f.y - 1.0, f.y - 1.0);
    return mix(mix(v.x, v.y, u.x), mix(v.z, v.w, u.x), u.y);
}

// Irregular hills and dips around 0, mostly between -2 and 2. The largest are
// about "size" across; "rough" says how much the smaller ones count.
float noise(vec2 p, float size, float rough, int seed)
{
    float sum = 0.0, part = 1.0, power = 0.0;
    vec2 at = p / size;
    for (int i = 0; i < 4; i++)
    {
        sum += part * ripple(at, seed + i);
        power += part * part;
        part *= rough;
        at = mat2(1.6, 1.2, -1.2, 1.6) * at + 7.3;
    }
    return 4.0 * sum / sqrt(power);
}

float soft(float from, float to, float x)
{
    float t = clamp((x - from) / (to - from), 0.0, 1.0);
    return t * t * (3.0 - 2.0 * t);
}
`;

    const outline = `
layout(location = 0) out vec4 near;
layout(location = 1) out vec4 far;

// Distance to a hex around (0, 0), 0 inside it.
float toHex(vec2 p)
{
    // All six sides look the same, so turn the spot to the side that faces right.
    float angle = mod(atan(p.y, p.x), 1.04719755) - 0.52359878;
    vec2 past = length(p) * vec2(cos(angle), abs(sin(angle))) - vec2(0.5 * ROW, 15.0);
    return past.x <= 0.0 ? 0.0 : length(vec2(past.x, max(past.y, 0.0)));
}

void main()
{
    vec2 p = gl_FragCoord.xy / scale;
    // Bends the straight edges of the hexes.
    p += vec2(noise(p, 15.0, 0.55, 11), noise(p, 15.0, 0.55, 21)) * 1.9;
    p += vec2(noise(p, 3.6, 0.6, 31), noise(p, 3.6, 0.6, 41)) * 0.42;

    ivec2 here = hexAt(p);
    const ivec2 around[7] = ivec2[7](ivec2(0), ivec2(1, 0), ivec2(1, -1), ivec2(0, -1), ivec2(-1, 0), ivec2(-1, 1), ivec2(0, 1));
    float land = 99.0, water = 99.0, mountain = 99.0, notMountain = 99.0, forest = 99.0, notForest = 99.0;
    float shoal = 99.0, notShoal = 99.0, barren = 99.0, notBarren = 99.0, reef = 99.0;
    for (int i = 0; i < 7; i++)
    {
        int kind = tileAt(here + around[i]).x;
        if (kind == 0) { continue; }     // the land and the sea go on past the edge of the map
        float d = toHex(p - centerOf(here + around[i]));
        bool wet = kind == SEA || kind == SHOAL || kind == BRIDGE || kind == REEF;
        if (wet) { water = min(water, d); } else { land = min(land, d); }
        if (kind == MOUNTAIN) { mountain = min(mountain, d); } else { notMountain = min(notMountain, d); }
        if (kind == FOREST) { forest = min(forest, d); } else { notForest = min(notForest, d); }
        if (wet) { if (kind == SHOAL) { shoal = min(shoal, d); } else { notShoal = min(notShoal, d); } }
        if (kind == BARREN) { barren = min(barren, d); }
        else if (!wet && kind != MOUNTAIN) { notBarren = min(notBarren, d); }
        if (kind == REEF) { reef = min(reef, d); }
    }

    float coast = min(water, 25.0) - min(land, 25.0);            // above 0 on land
    near = vec4(coast / 24.0 + 0.5, min(notMountain, 25.0) / 25.0 * step(mountain, notMountain),
                (min(notForest, 12.0) - min(forest, 12.0)) / 24.0 + 0.5,
                shoal > 50.0 ? 0.0 : soft(-2.5, 2.5, min(notShoal, 25.0) - shoal));
    far = vec4(barren > 50.0 ? 0.0 : soft(-3.0, 3.0, min(notBarren, 25.0) - barren), -min(coast, 0.0) / 25.0, reef < 0.01 ? 1.0 : 0.0, 1.0);
}
`;

    const surface = `
uniform sampler2D near;
uniform sampler2D far;
layout(location = 0) out vec4 paint;     // color; a = what it is: 0 ground, .25 water, .5 steel, .75 steel frame
layout(location = 1) out vec4 relief;    // height in two parts; b = ripples of the water

// Not "texture": that one needs its neighbors, which makes the loops below very slow to translate.
vec4 lookUp(sampler2D from, vec2 p) { return textureLod(from, p / board, 0.0); }

// A tree at "at" with radius r and height h over the ground: raises "high" and colors the spot.
void tree(vec2 p, vec2 at, float r, float h, float tone, float ground, float fine, inout float high, inout vec3 color)
{
    vec2 d = p - at;
    float angle = atan(d.y, d.x);
    float away = length(d) / (r * (1.0 + 0.13 * sin(5.0 * angle + tone * 60.0) + 0.08 * sin(9.0 * angle + tone * 99.0)));
    if (away >= 1.0) { return; }
    float top = ground + h * (0.42 + 0.58 * sqrt(1.0 - away * away)) + 0.4 * fine;
    if (top <= high) { return; }
    high = top;
    color = mix(vec3(0.085, 0.145, 0.045), vec3(0.20, 0.235, 0.075), tone) * (1.0 + 0.2 * fine) * (0.62 + 0.38 * (1.0 - away * away));
}

void main()
{
    vec2 p = gl_FragCoord.xy / scale;
    vec4 a = lookUp(near, p);
    vec4 b = lookUp(far, p);
    float coast = (a.x - 0.5) * 24.0, inside = a.y * 25.0, wood = (a.z - 0.5) * 24.0, shoal = a.w, barren = b.x;
    bool land = coast > 0.0;

    float broad = noise(p, 42.0, 0.5, 5), patches = noise(p, 9.0, 0.5, 6), grain = noise(p, 2.2, 0.7, 7), fine = noise(p, 0.9, 0.8, 8);
    float swell = noise(p, 24.0, 0.3, 51), bend = noise(p, 11.0, 0.3, 52);
    float high = 0.0, what = 0.0, ripples = 0.5;
    vec3 color;

    if (land)
    {
        // Grass
        color = mix(vec3(0.235, 0.285, 0.115), vec3(0.40, 0.385, 0.20), soft(-0.3, 1.7, broad * 0.7 + patches * 0.6));
        color = mix(color, vec3(0.15, 0.215, 0.075), soft(0.2, 1.9, -broad * 0.5 + patches * 0.8) * 0.8);
        color *= 1.0 + 0.10 * grain + 0.07 * fine;
        high = 0.5 * soft(0.0, 6.0, coast) * (1.0 + 0.25 * patches) + 0.05 * grain;

        // Dunes: a long slope on one side, a short steep one on the other
        float dry = soft(0.25, 0.75, barren + 0.10 * patches + 0.05 * grain);
        float wave = (p.x * 0.42 + p.y * 0.9) / 12.0 + swell * 0.55 + bend * 0.13;
        wave -= floor(wave);
        float dune = wave < 0.72 ? wave / 0.72 : (1.0 - wave) / 0.28;
        dune = dune * dune * (3.0 - 2.0 * dune);
        vec3 dust = mix(vec3(0.56, 0.43, 0.265), vec3(0.66, 0.53, 0.35), soft(-1.0, 1.2, patches * 0.35 + dune - 0.3));
        color = mix(color, dust * (1.0 + 0.05 * fine), dry);
        high += dry * (dune * 2.3 * clamp(0.6 + 0.5 * bend, 0.1, 1.5) + 0.035 * sin((p.x * 0.5 + p.y * 0.9) * 3.6 + bend * 5.0));

        // Beach
        float beach = soft(4.2, 1.6, coast + patches * 0.7 + grain * 0.3);
        color = mix(color, vec3(0.66, 0.58, 0.41) * (1.0 + 0.04 * fine), beach);

        // Mountains
        if (inside > 0.0)
        {
            float ridge = 1.0 - abs(noise(p, 26.0, 0.32, 61));
            float spur = 1.0 - 0.9 * abs(noise(p, 9.0, 0.36, 71));
            float rise = soft(-2.0, 17.0, inside) * (8.0 + 9.0 * max(ridge, -0.15 + 0.12 * patches) + 4.5 * spur * soft(1.0, 9.0, inside) + 0.5 * patches + 0.15 * grain);
            rise = max(rise, 0.0) * soft(0.0, 3.0, inside);
            vec3 rock = mix(vec3(0.40, 0.335, 0.265), vec3(0.27, 0.235, 0.20), soft(-1.0, 1.3, patches + grain * 0.5)) * (1.0 + 0.10 * grain + 0.07 * fine);
            rock = mix(rock, vec3(0.27, 0.28, 0.13), soft(0.4, -0.5, spur) * soft(13.0, 5.0, rise) * 0.6 * (1.0 - dry));
            rock = mix(rock, vec3(0.62, 0.58, 0.52), soft(0.7, 1.0, ridge * 0.5 + spur * 0.5) * soft(9.0, 16.0, rise) * 0.6);
            color = mix(color, rock, soft(0.6, 3.0, rise + grain * 0.3));
            high += rise;
        }

        // Forest: the dark ground first, then the crowns
        color = mix(color, vec3(0.09, 0.11, 0.045), soft(0.0, 2.0, wood) * 0.9);
    }
    else
    {
        what = 0.25;
        float deep = b.y * 25.0 + patches * 0.9;
        color = mix(vec3(0.035, 0.105, 0.155), vec3(0.055, 0.20, 0.235), soft(17.0, 5.0, deep + 2.0 * broad));
        color = mix(color, vec3(0.17, 0.37, 0.34), soft(6.0, 0.5, deep) * 0.85) * (1.0 + 0.05 * broad);

        float bank = swell * 0.6 + bend * 0.7;
        vec3 flat_ = mix(vec3(0.135, 0.345, 0.325), vec3(0.30, 0.43, 0.345), soft(-0.6, 1.3, bank + 0.12 * patches));
        flat_ = mix(flat_, vec3(0.50, 0.475, 0.345), soft(1.0, 2.0, bank + 0.1 * bend + 0.15 * patches) * 0.85);
        float shallow = soft(0.15, 0.9, shoal);
        color = mix(color, flat_, shallow * 0.95);

        float wave = (p.y * 0.95 + p.x * 0.3) / 13.0 + swell * 0.35 + bend * 0.14;
        wave -= floor(wave);
        float crest = soft(0.90, 0.985, wave + 0.006 * grain) * soft(1.0, 0.992, wave) * soft(-0.1, 0.8, noise(p, 16.0, 0.35, 31) + 0.12 * patches) * shallow;
        float shore = -coast;
        float foam = crest * 0.95 + soft(0.95, 0.25, shore + grain * 0.28) + 0.55 * soft(0.35, 0.1, abs(shore - 2.3 + 0.5 * patches)) * soft(-0.2, 0.9, grain);
        color = mix(color, vec3(0.80, 0.85, 0.84), clamp(foam, 0.0, 1.0) * 0.8);

        ripples = (noise(p, 3.2, 0.5, 81) * 0.16 + noise(p, 1.2, 0.7, 91) * 0.05) * (1.0 - 0.55 * shallow) + shallow * 0.5 * soft(0.72, 0.98, wave) * soft(1.0, 0.985, wave);
        ripples = 0.5 + 0.5 * ripples;

        // Rocks of a reef
        float stone = b.z * soft(0.9, 1.5, patches + 0.3 * grain);
        if (stone > 0.0)
        {
            what = 0.0;
            high = 2.2 * stone + 0.2 * grain;
            color = mix(vec3(0.62, 0.66, 0.62), vec3(0.24, 0.21, 0.17) * (1.0 + 0.12 * grain), soft(0.0, 0.25, stone));
        }
    }

    // The crowns of a wood, one in each cell of a grid
    float ground = high;
    if (wood > -4.0)
    {
        vec2 step_ = vec2(2.9, 2.52);
        int row = int(floor(p.y / step_.y));
        for (int j = row - 2; j <= row + 2; j++)
        {
            float shift = 0.5 * float(j & 1);
            int column = int(floor(p.x / step_.x - shift));
            for (int i = column - 1; i <= column + 2; i++)
            {
                vec2 one = chance(ivec2(i, j), 3), two = chance(ivec2(i, j), 4);
                vec2 at = (vec2(float(i) + shift, float(j)) + (one - 0.5) * 0.55) * step_;
                if ((lookUp(near, at).z - 0.5) * 24.0 < 0.9) { continue; }
                tree(p, at, mix(1.5, 2.4, two.x), mix(3.6, 5.8, two.y), pow(fract(one.x * 37.0), 1.4), ground, fine, high, color);
            }
        }
    }

    // Single trees and bushes, never on a building
    ivec2 cell = ivec2(floor(p / 8.0));
    for (int j = -1; j <= 1; j++)
    {
        for (int i = -1; i <= 1; i++)
        {
            ivec2 c = cell + ivec2(i, j);
            vec2 one = chance(c, 13), two = chance(c, 14), luck = chance(c, 15);
            vec2 at = (vec2(c) + one) * 8.0;
            vec4 there = lookUp(near, at);
            float dry = lookUp(far, at).x;
            float crowd = chance(c >> 2, 17).x > 0.85 ? 0.5 : 0.13;    // here and there a group
            if ((there.x - 0.5) * 24.0 < 5.0 || there.y > 0.0 || there.z > 0.45 || luck.x > crowd) { continue; }
            ivec2 home = hexAt(at);
            if (tileAt(home).y > 0 && length(at - centerOf(home)) < 23.0) { continue; }
            bool bush = dry > 0.5;
            tree(p, at, bush ? mix(0.5, 0.95, two.x) : mix(1.0, 1.8, two.x), bush ? mix(0.7, 1.3, two.y) : mix(2.2, 3.8, two.y), pow(luck.y, 1.4), ground, fine, high, color);
        }
    }

    // A bridge reaches into the hexes at its two ends
    ivec2 here = hexAt(p);
    const ivec2 around[7] = ivec2[7](ivec2(0), ivec2(1, 0), ivec2(1, -1), ivec2(0, -1), ivec2(-1, 0), ivec2(-1, 1), ivec2(0, 1));
    for (int i = 0; i < 7; i++)
    {
        ivec3 tile = tileAt(here + around[i]);
        if (tile.x != BRIDGE) { continue; }
        float turn = 0.52359878 - float(tile.z) * 1.04719755;    // 30, -30 or -90 degrees
        vec2 d = p - centerOf(here + around[i]);
        float along = d.x * cos(turn) + d.y * sin(turn), across = abs(-d.x * sin(turn) + d.y * cos(turn));
        if (abs(along) > 30.0 || across > 5.7) { continue; }
        if (across < 4.7)
        {
            what = 0.5;
            high = across > 3.95 ? 3.7 : 3.3;
            color = across > 3.95 ? vec3(0.55, 0.56, 0.57) : vec3(0.215, 0.215, 0.22) * (1.0 + 0.06 * fine);
            if (across < 0.2 && fract(along / 4.0) < 0.48) { color = vec3(0.85, 0.83, 0.7); }
        }
        if (abs(along) < 23.0 && across > 4.85 && across < 5.55) { what = 0.75; high = 8.1; color = vec3(0.42, 0.48, 0.50); }
        if (across < 5.2 && abs(fract(along / 11.0 + 0.5) - 0.5) * 11.0 < 0.35 && abs(along) < 23.0) { what = 0.75; high = 8.1; color = vec3(0.45, 0.51, 0.53); }
    }

    paint = vec4(sqrt(clamp(color, 0.0, 1.0)), what);
    float whole = clamp(high / MOST, 0.0, 1.0) * 255.0;
    relief = vec4(floor(whole) / 255.0, fract(whole), ripples, 1.0);
}
`;

    const view = `
uniform sampler2D paint;
uniform sampler2D relief;
out vec4 result;

const float SLANT = 0.45;                                 // how far a spot moves up the picture for each unit of height
const vec2 TO_SUN = vec2(-0.78801, -0.61566);
const float SUN_COS = 0.74314, SUN_SIN = 0.66913, SUN_TAN = 0.90040;

ivec2 last;

float heightAt(ivec2 at)
{
    vec2 v = texelFetch(relief, clamp(at, ivec2(0), last), 0).xy;
    return (v.x + v.y / 255.0) * MOST;
}

// The same with the ripples of the water, for the light only.
float litHeight(ivec2 at)
{
    vec4 v = texelFetch(relief, clamp(at, ivec2(0), last), 0);
    return (v.x + v.y / 255.0) * MOST + (v.z - 0.5) * 2.0;
}

void main()
{
    last = textureSize(relief, 0) - 1;
    ivec2 pixel = ivec2(gl_FragCoord.x, float(last.y + 1) - gl_FragCoord.y);
    if (tileAt(hexAt((vec2(pixel) + 0.5) / scale)).x == 0) { result = vec4(0.039, 0.039, 0.071, 1.0); return; }

    // What is seen here: the nearest spot further down that reaches up to this line of sight.
    ivec2 spot = pixel;
    float seen = 0.0;
    for (int d = int(24.0 * SLANT * scale); d > 0; d--)
    {
        ivec2 at = pixel + ivec2(0, d);
        float z = float(d) / (SLANT * scale);
        if (heightAt(at) < z) { continue; }
        // A steel frame is open: look on between its beams.
        if (texelFetch(paint, min(at, last), 0).a > 0.7 && z > 3.9 && z < 7.3)
        {
            float x = float(at.x) / scale;
            if (abs(mod(x * 0.9 + z, 5.2) - 2.6) > 0.55 && abs(mod(x * 0.9 - z, 5.2) - 2.6) > 0.55) { continue; }
        }
        spot = at; seen = z;
        break;
    }

    vec4 top = texelFetch(paint, min(spot, last), 0);
    vec3 color = top.rgb * top.rgb;
    float high = heightAt(spot);
    bool water = abs(top.a - 0.25) < 0.1;
    bool side = top.a > 0.4 && high - seen > 0.5;

    vec2 slope = clamp(vec2(litHeight(spot + ivec2(1, 0)) - litHeight(spot - ivec2(1, 0)), litHeight(spot + ivec2(0, 1)) - litHeight(spot - ivec2(0, 1))) * 0.5 * scale, -3.0, 3.0);
    float length_ = sqrt(1.0 + dot(slope, slope));
    float sun = clamp((-dot(slope, TO_SUN) * SUN_COS + SUN_SIN) / length_, 0.0, 1.0);

    float shadow = 0.0;
    for (int i = 1; i <= 34; i++)
    {
        float t = 0.3 * float(i) + 0.013 * float(i * i);
        float over = heightAt(spot + ivec2(TO_SUN * t * scale)) - high - t * SUN_TAN;
        shadow = max(shadow, clamp(over * 2.1, 0.0, 1.0));
    }

    float close = 0.0, wide = 0.0;
    for (int i = 0; i < 8; i++)
    {
        float turn = float(i) * 0.785398;
        vec2 way = vec2(cos(turn), sin(turn)) * scale;
        close += heightAt(spot + ivec2(way * 1.8)) / 8.0;
        wide += heightAt(spot + ivec2(way * 5.5)) / 8.0;
    }
    float hollow = clamp((close - high) * 0.11, 0.0, 0.45) + clamp((wide - high) * 0.03, 0.0, 0.2);

    if (side) { color *= 0.8; sun = 0.35; hollow = 0.0; }
    vec3 light = sun * (1.0 - shadow) * vec3(1.95, 1.80, 1.52) + (0.72 + 0.28 / length_) * (1.0 - hollow) * vec3(0.50, 0.60, 0.74);
    color *= light;
    if (water) { color += pow(clamp(-dot(slope, TO_SUN) * 0.9 + 0.05, 0.0, 1.0), 3.0) * (1.0 - shadow) * vec3(1.0, 0.97, 0.9) * 0.45; }

    color *= 0.50;
    color = clamp(color * (2.51 * color + 0.03) / (color * (2.43 * color + 0.59) + 0.14), 0.0, 1.0);
    color = (pow(color, vec3(1.0 / 2.2)) - 0.5) * 1.04 + 0.5;
    float gray = dot(color, vec3(1.0 / 3.0));
    result = vec4(gray + (color - gray) * 1.08, 1.0);
}
`;

    // The numbers the programs know the ground by. Water that no unit can stand in looks like sea.
    const kinds = { Sea: 1, River: 1, Plains: 2, Forest: 3, Mountain: 4, Shoal: 5, Barren: 6, Bridge: 7, Reef: 8 };
    const wet = new Set(["Sea", "River", "Bridge", "Reef"]);

    // One pixel for each hex.
    const mapPixels = ({ width, height, tiles }) => {
        const pixels = new Uint8Array(width * height * 4);
        const terrain = new Map(tiles.map(t => [`${t.q},${t.r}`, t.terrain]));
        const isLand = (q, r) => terrain.has(`${q},${r}`) && !wet.has(terrain.get(`${q},${r}`)) ? 1 : 0;
        for (const { q, r, terrain: ground, hasBuilding } of tiles) {
            const at = ((r + (q >> 1)) * width + q) * 4;
            // A bridge runs between the two opposite sides that have the most land.
            const ends = [[1, 0], [1, -1], [0, -1]].map(([dq, dr]) => isLand(q + dq, r + dr) + isLand(q - dq, r - dr));
            // A building in the mountains stands on flat ground: rocks would stick out around it.
            const kind = hasBuilding && ground === "Mountain" ? kinds.Plains : kinds[ground] ?? kinds.Plains;
            pixels.set([kind, hasBuilding ? 1 : 0, ends.indexOf(Math.max(...ends)), 255], at);
        }
        return pixels;
    };

    // Random numbers, the same every time, so that a map always looks the same. Each
    // pixel also holds the numbers of the pixels to its right and below it.
    const dicePixels = () => {
        const numbers = new Uint8Array(256 * 256);
        let state = 20270101;
        for (let i = 0; i < numbers.length; i++) {
            state = Math.imul(state ^ (state >>> 15), state | 1);
            state ^= state + Math.imul(state ^ (state >>> 7), state | 61);
            numbers[i] = (state ^ (state >>> 14)) & 255;
        }
        const pixels = new Uint8Array(numbers.length * 4);
        for (let y = 0; y < 256; y++) {
            for (let x = 0; x < 256; x++) {
                const [right, below] = [(x + 1) & 255, ((y + 1) & 255) * 256];
                pixels.set([numbers[y * 256 + x], numbers[y * 256 + right], numbers[below + x], numbers[below + right]], (y * 256 + x) * 4);
            }
        }
        return pixels;
    };

    const paint = async map => {
        // A phone gets a smaller picture: its screen cannot show more, and its memory is short.
        const scale = Math.min(screen.width, screen.height) < 600 ? 2 : 3;
        const canvas = document.createElement("canvas");
        canvas.width = Math.round(map.boardWidth * scale);
        canvas.height = Math.round(map.boardHeight * scale);
        const gl = canvas.getContext("webgl2", { alpha: false, antialias: false, depth: false, preserveDrawingBuffer: true });
        if (!gl || Math.max(canvas.width, canvas.height) > gl.getParameter(gl.MAX_TEXTURE_SIZE)) {
            return null;
        }

        try {
            const background = gl.getExtension("KHR_parallel_shader_compile");
            const texture = (width, height, pixels, filter) => {
                const t = gl.createTexture();
                gl.bindTexture(gl.TEXTURE_2D, t);
                gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
                for (const [name, value] of [[gl.TEXTURE_MIN_FILTER, filter], [gl.TEXTURE_MAG_FILTER, filter], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) {
                    gl.texParameteri(gl.TEXTURE_2D, name, value);
                }
                return t;
            };

            const compile = (type, source) => {
                const shader = gl.createShader(type);
                gl.shaderSource(shader, source);
                gl.compileShader(shader);
                return shader;
            };

            // Runs one program over a picture. In strips, with a pause after each: a slow
            // graphics card would otherwise freeze the page, and the browser would stop it.
            const run = async (source, inputs, outputs, pixelsForUnit, strips) => {
                const program = gl.createProgram();
                gl.attachShader(program, compile(gl.VERTEX_SHADER, "#version 300 es\nvoid main() { gl_Position = vec4(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0, 0.0, 1.0); }"));
                gl.attachShader(program, compile(gl.FRAGMENT_SHADER, common + source));
                gl.linkProgram(program);
                // Translating a program takes a second or more on some computers. Asking for the
                // result before it is there would freeze the page for that long.
                while (background && !gl.getProgramParameter(program, background.COMPLETION_STATUS_KHR)) {
                    await new Promise(resolve => setTimeout(resolve, 20));
                }
                if (!gl.getProgramParameter(program, gl.LINK_STATUS)) {
                    throw new Error(gl.getAttachedShaders(program).map(s => gl.getShaderInfoLog(s)).join("\n") || gl.getProgramInfoLog(program));
                }

                const width = Math.round(map.boardWidth * pixelsForUnit);
                const height = Math.round(map.boardHeight * pixelsForUnit);
                gl.bindFramebuffer(gl.FRAMEBUFFER, outputs.length ? gl.createFramebuffer() : null);
                outputs.forEach((t, i) => gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0 + i, gl.TEXTURE_2D, t, 0));
                if (outputs.length) {
                    gl.drawBuffers(outputs.map((_, i) => gl.COLOR_ATTACHMENT0 + i));
                }
                gl.useProgram(program);
                Object.entries(inputs).forEach(([name, t], i) => {
                    gl.activeTexture(gl.TEXTURE0 + i);
                    gl.bindTexture(gl.TEXTURE_2D, t);
                    gl.uniform1i(gl.getUniformLocation(program, name), i);
                });
                gl.uniform2f(gl.getUniformLocation(program, "board"), map.boardWidth, map.boardHeight);
                gl.uniform1f(gl.getUniformLocation(program, "scale"), pixelsForUnit);
                gl.viewport(0, 0, width, height);
                gl.enable(gl.SCISSOR_TEST);
                for (let i = 0; i < strips; i++) {
                    const from = Math.floor(height * i / strips);
                    gl.scissor(0, from, width, Math.floor(height * (i + 1) / strips) - from);
                    gl.drawArrays(gl.TRIANGLES, 0, 3);
                    gl.flush();
                    await new Promise(resolve => setTimeout(resolve, 0));
                }
            };

            const half = [Math.round(map.boardWidth * 2), Math.round(map.boardHeight * 2)];
            const full = [canvas.width, canvas.height];
            const ground = texture(map.width, map.height, mapPixels(map), gl.NEAREST);
            const dice = texture(256, 256, dicePixels(), gl.NEAREST);
            const near = texture(...half, null, gl.LINEAR);
            const far = texture(...half, null, gl.LINEAR);
            const color = texture(...full, null, gl.NEAREST);
            const relief = texture(...full, null, gl.NEAREST);
            await run(outline, { map: ground, dice }, [near, far], 2, 2);
            await run(surface, { map: ground, dice, near, far }, [color, relief], scale, 8);
            await run(view, { map: ground, paint: color, relief }, [], scale, 8);
            if (gl.isContextLost()) {
                return null;
            }

            const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/jpeg", 0.92));
            return blob && URL.createObjectURL(blob);
        } finally {
            // Gives the memory back now; the browser may otherwise keep it for a long time.
            gl.getExtension("WEBGL_lose_context")?.loseContext();
        }
    };

    // The last picture: a new game on the same map shows it at once.
    let painted = { map: "", url: null };

    return {
        // The address of the finished picture, or null where the browser cannot make
        // one. The board then keeps its drawn hexes.
        paint: async map => {
            const wanted = JSON.stringify(map);
            if (painted.map === wanted) {
                return painted.url;
            }
            try {
                const url = await paint(map);
                if (url) {
                    URL.revokeObjectURL(painted.url);
                    painted = { map: wanted, url };
                }
                return url;
            } catch (e) {
                console.warn("The land could not be painted:", e);
                return null;
            }
        },
    };
})();
