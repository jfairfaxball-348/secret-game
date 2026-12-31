// Cut across the inside of the clay. R is elevation, G depth, B speed,
// A the thickness of the glaze lost. Use the actual wet front for the glint.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D relief : filter_linear, repeat_disable;
uniform vec4 page;  // aspect, size of the grid in heights, time, opacity
uniform vec4 pour;  // direction, water left, rain
uniform vec2 mouth;

float grit(vec2 p) {
    vec3 v = fract(p.xyx * vec3(.11369,.1031,.0973));
    v += dot(v, v.yzx + 19.19);
    return fract((v.x + v.y) * v.z);
}

float clay(vec2 p) {
    vec2 u = fract(p), a = floor(p);
    u = u*u*(3.0-2.0*u);
    return mix(mix(grit(a),grit(a+vec2(1,0)),u.x),mix(grit(a+vec2(0,1)),grit(a+1.0),u.x),u.y);
}

vec3 metal(vec3 n, float d, float speed, vec2 p) {
    float ripple = sin(length(p-mouth)*2.5-page.z*(4.0+min(speed,2.0)));
    vec3 eye = reflect(vec3(0,0,-1),n);
    float seam = eye.y + .24*eye.x + .18*ripple + .16*sin(p.x*1.3+p.y-page.z);
    vec3 sheen = mix(vec3(.24,.41,.47),vec3(1,.995,.94),smoothstep(-.23,.13,seam));
    sheen += vec3(.32,.31,.29) * (1.-smoothstep(.02,.10,abs(seam+.53)));
    return mix(vec3(.92,.97,.96),sheen,smoothstep(.02,.38,d)) + .25*pow(1.0-n.z,2.0);
}

void fragment() {
    vec2 p = (UV-.5) * vec2(page.x,1) * (128.0/page.y);
    vec2 uv = p / 128.0 + .5;
    float r = length(p);
    float a = atan(p.y,p.x+1e-6);
    float dust = grit(floor(p*9.0))-.5;
    float roc = clay(p*.12);
    float ridge = 58.7 + 1.95*sin(8.0*a+1.4) + .92*sin(15.0*a+roc) + 2.5*(roc-.5);
    float edge = r-ridge;
    float chosen = smoothstep(.895,.946,dot(p/max(r,.1),pour.xy));
    float grain = dust*.023;
    vec3 col = mix(vec3(.019,.057,.072),vec3(.106,.208,.225),clamp(.48-p.y*.006+.19*roc-.003*r,0.,1.));
    float silk = sin(3.0*edge+roc+.6*clay(p*.46));
    col += .034*vec3(.62,.79,.76)*smoothstep(.77,1.,silk)*exp(-.063*abs(edge));
    col *= 1.0-.64*exp(-.19*abs(edge-2.6));
    if (edge < 1.75) {
        vec4 cell = texture(relief,uv);
        vec2 off = vec2(.005,0);
        vec2 dx = texture(relief,uv+off).rg-texture(relief,uv-off).rg;
        vec2 dy = texture(relief,uv+off.yx).rg-texture(relief,uv-off.yx).rg;
        vec3 rock = normalize(vec3(-dx.x,-dy.x,.63));
        float l = dot(rock,normalize(vec3(-.48,-.78,.5)));
        float h = cell.r;
        float stratum = h*1.73 + roc*.38 + .15*clay(p*1.12);
        float band = smoothstep(.38,.49,abs(fract(stratum)-.5));
        float shadow = smoothstep(4.,13.7,h);
        vec3 bed = mix(vec3(.16,.26,.27),vec3(.71,.69,.60),.23+.69*shadow);
        bed *= .63 + .42*l + .09*roc - .15*band + .04*sin(stratum*2.8);
        bed = mix(bed,vec3(.12,.21,.22),.54*smoothstep(.0,.47,cell.a));
        bed *= .72 + .28*chosen;
        bed += vec3(.055,.057,.048)*chosen;
        bed += .25*exp(-abs(edge+.37)*3.);
        bed *= 1.-.75*smoothstep(-.36,.18,edge);
        float wet = smoothstep(.014,.064,cell.g);
        vec3 n = normalize(vec3(-dx.x-dx.y,-dy.x-dy.y,.99));
        vec3 pool = metal(n,cell.g,cell.b,p);
        bed = mix(bed,pool,wet);
        bed += .25*vec3(.71,.87,.9)*exp(-19.*abs(cell.g-.036))*smoothstep(.0,.03,cell.g);
        float circle = r + (roc-.5)*.78;
        bed = mix(bed,vec3(.032,.064,.075),1.-smoothstep(8.,9.,circle));
        float radius = pow(pour.z,.43)*6.62;
        if (r < radius && radius > 0.0) {
            vec2 q = p/radius;
            vec3 normal = vec3(q,sqrt(max(0.,1.-dot(q,q))));
            bed = metal(normal,.58,.0,p);
            bed += .38*smoothstep(.7,1.,dot(normal,normalize(vec3(-.5,-.4,1.))));
        }
        col = mix(col,bed,1.-smoothstep(1.2,1.55,edge));
        grain *= 2.45;
    }
    if (pour.w > 0.) {
        float column = floor(p.x*.38);
        float start = grit(vec2(column,3.));
        vec2 drop = vec2(p.x*.38,p.y*.104-page.z*(3.1+start*1.85)+start*41.);
        float k = grit(floor(drop));
        float rain = (1.-smoothstep(.0,.045,abs(fract(drop.x)-k))) * (1.-smoothstep(.0,.41,abs(fract(drop.y)-.45)));
        col = mix(col,vec3(.89,.93,.94),.78*rain*step(.54-.39*pour.w,k)*pour.w*(1.-smoothstep(52.,92.,r)));
    }
    COLOR = vec4(col+grain,page.w);
}
