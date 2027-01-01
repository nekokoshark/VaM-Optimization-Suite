struct Sphere { float3 p; float radius; float friction; float3 delta; };
struct Line { float3 a; float3 b; float ra; float rb; float friction; float3 da; float3 db; float3 delta; };
struct Bounds { float4 low; float4 high; };
RWStructuredBuffer<Sphere> spheres : register(u1);
RWStructuredBuffer<Line> lines : register(u1);
RWStructuredBuffer<Bounds> bounds : register(u2);
cbuffer Parameters : register(b0) { uint count; uint3 padding; };
[numthreads(64,1,1)] void BuildS(uint3 id:SV_DispatchThreadID) {
    uint start=id.x*16; if(start>=count) return;
    float3 lo=3.4e38,hi=-3.4e38; bool valid=true;
    for(uint i=start;i<min(start+16,count);++i) {
        Sphere s=spheres[i]; float r=abs(s.radius);
        valid=valid && all(abs(s.p)<1e12) && r<1e12;
        lo=min(lo,s.p-r); hi=max(hi,s.p+r);
    }
    float3 margin=max(1e-5,1e-6*max(abs(lo),abs(hi)));
    Bounds b; b.low=float4(lo-margin,valid?1:0); b.high=float4(hi+margin,0); bounds[id.x]=b;
}
[numthreads(64,1,1)] void BuildL(uint3 id:SV_DispatchThreadID) {
    uint start=id.x*16; if(start>=count) return;
    float3 lo=3.4e38,hi=-3.4e38; bool valid=true;
    for(uint i=start;i<min(start+16,count);++i) {
        Line s=lines[i]; float r=max(abs(s.ra),abs(s.rb));
        valid=valid && all(abs(s.a)<1e12) && all(abs(s.b)<1e12) && r<1e12;
        float3 segment=s.b-s.a; valid=valid && dot(segment,segment)>1e-20;
        lo=min(lo,min(s.a,s.b)-r); hi=max(hi,max(s.a,s.b)+r);
    }
    float3 margin=max(1e-5,1e-6*max(abs(lo),abs(hi)));
    Bounds b; b.low=float4(lo-margin,valid?1:0); b.high=float4(hi+margin,0); bounds[id.x]=b;
}
