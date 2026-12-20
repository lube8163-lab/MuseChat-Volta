// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// QPN8 storage already interleaves the half2 lanes at an offset of 16 bits.
// Recover both nibbles directly, without byte permutes or lossy bias folding.
template<int Style>
static __device__ __forceinline__ void native_word(unsigned u,half2 s,half2 b,half2 * y) {
    const unsigned off=0x64006400u;
    const half2 base=*reinterpret_cast<const half2*>(&off);
    const half2 inv=__float2half2_rn(0.0625f);
    const half2 neg=__float2half2_rn(-64.f);
#pragma unroll
    for(int i=0;i<2;++i) {
        unsigned w=u>>(8*i);
        unsigned x0=(w&0x000f000fu)|off;
        unsigned x1;
        half2 q0=__hsub2(*reinterpret_cast<const half2*>(&x0),base);
        half2 q1;
        if constexpr(Style==1){
            x1=((w>>4)&0x000f000fu)|off;
            q1=__hsub2(*reinterpret_cast<const half2*>(&x1),base);
        } else {
            x1=(w&0x00f000f0u)|off;
            q1=__hfma2(*reinterpret_cast<const half2*>(&x1),inv,neg);
        }
        y[2*i]=__hfma2(q0,s,b);
        y[2*i+1]=__hfma2(q1,s,b);
    }
}
template<int Style>
static __device__ __forceinline__ void native_group(const qskinny_code (&r)[2],half2 h,half2 *y){
    half2 s=__low2half2(h),b=__high2half2(h);
#pragma unroll
    for(int j=0;j<2;++j){
        native_word<Style>((unsigned)r[j].lo,s,b,y+8*j);
        native_word<Style>((unsigned)(r[j].lo>>32),s,b,y+8*j+4);
    }
}

