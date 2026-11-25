#version 330 core

// Tema A: ceas analogic desenat integral in fragment shader.

in vec3 vColor;
in vec2 vUV;

uniform bool uShowUV;
uniform float uTime;

uniform float uHourAngle;       // unghiul orarului, in radiani, de la ora 12 in sens orar
uniform float uMinuteAngle;     // unghiul minutarului, in radiani
uniform float uSecondAngle;     // unghiul secundarului, in radiani (cu salt EaseOut)
uniform float uRimWidth;        // grosimea ramei exterioare
uniform float uTickLength;      // lungimea gradatiilor pentru ore
uniform int uShowSecondHand;    // 1 = afiseaza secundarul, 0 = ascuns

uniform vec3 uDialColor;        // culoarea cadranului (Tween zi <-> noapte)
uniform vec3 uMarkColor;        // culoarea gradatiilor si a acelor principale
uniform vec3 uRimColor;         // culoarea ramei
uniform vec3 uAccentColor;      // culoarea secundarului
uniform float uNightMix;        // 0 = tema de zi, 1 = tema de noapte

out vec4 FragColor;

const float TWO_PI = 6.2831853;

float sdSegment(vec2 p, vec2 a, vec2 b)
{
    vec2 pa = p - a, ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

void main()
{
    if (uShowUV)
    {
        FragColor = vec4(vUV, 0.0, 1.0);
        return;
    }

    vec2 p = vUV * 2.0 - 1.0;
    float r = length(p);
    float aa = max(fwidth(r), 0.002);
    float aaSeg = max(max(fwidth(p.x), fwidth(p.y)), 0.002);

    float outerRadius = 0.94;
    float dialRadius = outerRadius - uRimWidth;

    // Transparenta in afara cadranului rotund
    float clockAlpha = 1.0 - smoothstep(outerRadius - aa, outerRadius + aa, r);
    if (clockAlpha <= 0.001)
    {
        FragColor = vec4(0.0);
        return;
    }

    // Cadranul de baza cu o usoara umbrire radiala
    vec3 color = uDialColor * (1.0 - 0.06 * smoothstep(0.0, dialRadius, r));
    vec3 markCol = uMarkColor * (1.0 + 0.04 * uNightMix * sin(uTime * 2.0));

    // Cele 60 de gradatii (12 ale orelor mai lungi si mai groase)
    float angle = atan(p.x, p.y);
    float stepAngle = TWO_PI / 60.0;
    float idx = round(angle / stepAngle);
    float tickAngle = idx * stepAngle;
    vec2 tickDir = vec2(sin(tickAngle), cos(tickAngle));
    bool isHourTick = mod(idx + 60.0, 5.0) < 0.5;

    float tickOuter = dialRadius - 0.035;
    float tickInner = tickOuter - (isHourTick ? uTickLength : uTickLength * 0.48);
    float tickHalfW = isHourTick ? 0.013 : 0.0055;
    float dTick = sdSegment(p, tickDir * tickInner, tickDir * tickOuter) - tickHalfW;
    float tickMask = 1.0 - smoothstep(-aaSeg, aaSeg, dTick);
    color = mix(color, markCol, tickMask);

    // Rama metalica cu profil reliefat si luciu directional
    float rimMask = smoothstep(dialRadius - aa, dialRadius + aa, r);
    float rimT = clamp((r - dialRadius) / max(uRimWidth, 0.001), 0.0, 1.0);
    float bevel = sin(rimT * 3.14159265);
    float sheen = 0.88 + 0.16 * dot(normalize(p + vec2(1e-5)), vec2(-0.6, 0.8));
    vec3 rimCol = uRimColor * (0.72 + 0.38 * bevel) * sheen;
    color = mix(color, rimCol, rimMask);

    // Sant subtire la imbinarea dintre rama si cadran, plus marginea exterioara
    float innerGroove = 1.0 - smoothstep(0.0, 0.010, abs(r - dialRadius));
    float outerBorder = 1.0 - smoothstep(0.0, 0.012, abs(r - outerRadius));
    color = mix(color, uRimColor * 0.25, innerGroove * 0.65);
    color = mix(color, uRimColor * 0.30, outerBorder * 0.55);

    // Acele ceasului (cu o umbra discreta sub ele)
    vec2 shadowOffset = vec2(0.012, -0.014);
    float shadowStrength = mix(0.18, 0.35, uNightMix);

    vec2 hourDir = vec2(sin(uHourAngle), cos(uHourAngle));
    vec2 hourA = -0.08 * hourDir;
    vec2 hourB = (dialRadius * 0.50) * hourDir;
    float dHourShadow = sdSegment(p - shadowOffset, hourA, hourB) - 0.023;
    float dHour = sdSegment(p, hourA, hourB) - 0.022;
    color = mix(color, color * (1.0 - shadowStrength), 1.0 - smoothstep(-aaSeg * 2.0, aaSeg * 2.0, dHourShadow));
    color = mix(color, markCol, 1.0 - smoothstep(-aaSeg, aaSeg, dHour));

    vec2 minDir = vec2(sin(uMinuteAngle), cos(uMinuteAngle));
    vec2 minA = -0.10 * minDir;
    vec2 minB = (dialRadius * 0.76) * minDir;
    float dMinShadow = sdSegment(p - shadowOffset, minA, minB) - 0.015;
    float dMin = sdSegment(p, minA, minB) - 0.014;
    color = mix(color, color * (1.0 - shadowStrength), 1.0 - smoothstep(-aaSeg * 2.0, aaSeg * 2.0, dMinShadow));
    color = mix(color, markCol, 1.0 - smoothstep(-aaSeg, aaSeg, dMin));

    if (uShowSecondHand == 1)
    {
        vec2 secDir = vec2(sin(uSecondAngle), cos(uSecondAngle));
        vec2 secA = -0.17 * secDir;
        vec2 secB = (dialRadius * 0.84) * secDir;
        float dSecShadow = sdSegment(p - shadowOffset, secA, secB) - 0.007;
        float dSec = sdSegment(p, secA, secB) - 0.0065;
        color = mix(color, color * (1.0 - shadowStrength), 1.0 - smoothstep(-aaSeg * 2.0, aaSeg * 2.0, dSecShadow));
        color = mix(color, uAccentColor, 1.0 - smoothstep(-aaSeg, aaSeg, dSec));
    }

    // Capacul central
    float capOuter = 1.0 - smoothstep(0.030 - aaSeg, 0.030 + aaSeg, r);
    float capInner = 1.0 - smoothstep(0.020 - aaSeg, 0.020 + aaSeg, r);
    color = mix(color, markCol, capOuter);
    color = mix(color, uAccentColor, capInner);

    FragColor = vec4(color * vColor, clockAlpha);
}

