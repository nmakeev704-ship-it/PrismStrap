// Windowed SDR color grade. The source remains in BGRA8 display space.
Texture2D<float4> image : register(t0);
Texture2D<float4> previous : register(t1);
cbuffer Grade : register(b0) {
    float2 crop;
    float gammaValue;
    float contrast;
    float saturation;
    float warmth;
    float sharpness;
    float bloom;
    float grain;
    float blur;
    float time;
    float padding;
};

float4 VS(uint id : SV_VertexID) : SV_Position {
    return float4(id == 2 ? 3 : -1, id == 1 ? 3 : -1, 0, 1);
}
float3 sampleAt(int2 p) { return image.Load(int3(p, 0)).rgb; }
float4 PS(float4 screen : SV_Position) : SV_Target {
    int2 p = (int2)(screen.xy + crop);
    float3 c = sampleAt(p);
    uint w, h;
    image.GetDimensions(w,h);
    if (sharpness > 0 && p.x > 0 && p.y > 0 && p.x+1 < (int)w && p.y+1 < (int)h) {
        float3 neighbors = (sampleAt(p+int2(1,0)) + sampleAt(p-int2(1,0)) +
                            sampleAt(p+int2(0,1)) + sampleAt(p-int2(0,1))) * 0.25;
        c += clamp(c-neighbors, -0.08, 0.08) * sharpness;
    }
    if (blur>0) c=lerp(c,previous.Load(int3(p,0)).rgb,blur*0.48);
    if (bloom>0){
        float3 glow=0;
        [unroll] for(int i=0;i<16;i++){
            float a=i*2.39996;
            int2 q=p+int2(float2(cos(a),sin(a))*(1.5+i*0.85));
            float3 light=sampleAt(clamp(q,int2(0,0),int2(w-1,h-1)));
            glow+=light*smoothstep(0.65,1,dot(light,float3(.2126,.7152,.0722)));
        }
        c+=bloom*(1-c)*glow/16;
    }
    c = pow(saturate(c), 1.0 / gammaValue);
    // S-curve preserves the end points and lifts contrast near mid-grey.
    c += (contrast - 1.0) * 4.0 * c * (1.0-c) * (c-0.5);
    float luma = dot(c, float3(0.2126,0.7152,0.0722));
    c = lerp(luma.xxx, c, saturation);
    c += warmth * float3(0.23,0.025,-0.27) * c * (1.0-c);
    if(grain>0)c+=(frac(52.982*frac(dot(float2(p)+time,float2(.06711056,.00583715))))-.5)*grain*.16;
    return float4(saturate(c), 1);
}
