// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Convert the two unsigned 6-bit factors as a packed pair, using the exact
// FP16 spacing of 1 at 1024. Flip only the sign of the second lane.
// This replaces scalar integer conversions without changing Q4_K or its scales.
static __device__ __forceinline__ half2 pace_scale(uint4 a, int j){
    const int shift=(j&3)*8;
    unsigned together=((a.y>>shift)&255u)|(((a.z>>shift)&255u)<<16);
    unsigned v=a.w>>shift;
    unsigned octet=(v&15u)|((v&0xf0u)<<12);
    unsigned pair=(j<4) ? together&0x003f003fu : octet|((together&0x00c000c0u)>>2);
    const unsigned base=0x64006400u;
    unsigned raw=pair|base;
    half2 factors=__hsub2(*reinterpret_cast<half2*>(&raw),*reinterpret_cast<const half2*>(&base));
    unsigned bits=(*reinterpret_cast<unsigned*>(&factors))^0x80000000u;
    return __hmul2(*reinterpret_cast<half2*>(&a.x),*reinterpret_cast<half2*>(&bits));
}
