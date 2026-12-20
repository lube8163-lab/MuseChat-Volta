// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Volta m8. A whole metadata block stays with one warp when split divides K/256.
// Project the gate and up in independent warps. Join them only once, at the SiLU.
template<int K,int S,int C,bool Pair,bool Aux,int Occ,int UN,bool HalfOutput=false,bool Striped=false>
__global__ void __launch_bounds__(32*S*(Pair?2:1),Occ)
tile8(const uint8_t* __restrict__ w, const uint8_t* __restrict__ u,
      const half* __restrict__ x, float* __restrict__ y, int n,
      const half2* __restrict__ aux, const half2* __restrict__ aux2) {
    static_assert(K%(32*S)==0);
    constexpr int V=Pair?2:1;
    __shared__ float part[V*S][256];
    int tid=threadIdx.x, lane=tid&31, z=tid>>5, t=blockIdx.x;
    int side=Pair && z>=S, warp=z-side*S;
    int r=(lane&3)+((lane&16)?4:0);
    auto a=side?u:w;
    auto scale=side?aux2:aux;
    auto code=(const uint2*)a + (size_t)t*2*K+lane;
    auto header=(const uint4*)(a+(size_t)n*K/2)+t*32+lane;
    int base=warp*(K/32/S);
    float d[C][8]={};
    uint4 meta={};
#pragma unroll UN
    for(int it=0;it<K/32/S;++it){
        int j=base+it;
        if constexpr(!Aux){
            if(!it || (j&7)==0) meta=__ldg(header+(j>>3)*n);
        }
        qskinny_code pack[2]={volta_read<4>(code+j*64),volta_read<4>(code+j*64+32)};
        half2 f;
        if constexpr(Aux) f=scale[(t*K/32+j)*32+lane];
        else f=pace_scale(meta,j&7);
        half2 b[16];native_group<2>(pack,f,b);
        const uint4 *px=(const uint4*)(x+(Striped ? j*256+r*8 : r*K+j*32));
        auto q=(const unsigned*)b;
#pragma unroll
        for(int h=0;h<4;h++){
            uint4 v=__ldg(px+(Striped ? h*8 : h));
            Q4K_SKINNY_MMA_8N8K4(d[0],v.x,v.y,q[4*h],q[4*h+1]);
            Q4K_SKINNY_MMA_8N8K4(d[1%C],v.z,v.w,q[4*h+2],q[4*h+3]);
        }
    }
#pragma unroll
    for(int i=0;i<8;i++){
        int row=(i&2)+((lane&16)?4:0)+(lane&1);
        int col=((lane>>2)&3)*8+(i&1)+(lane&2)+(i&4);
        float v=d[0][i];
        if constexpr(C==2)v+=d[1][i];
        part[z][row*32+(col^(row&5))]=v;
    }
    __syncthreads();
    if(tid<256){
        float g=0,uval=0;
#pragma unroll
        for(int j=0;j<S;++j){
            g+=part[j][tid^((tid>>5)&5)];
            if constexpr(Pair)uval+=part[j+S][tid^((tid>>5)&5)];
        }
        float out=Pair?(g/(1+expf(-g)))*uval:g;
        const int loc=(tid>>5)*n+t*32+(tid&31);
        if constexpr(HalfOutput && Striped){
            int j=t*32+(tid&31);
            ((half*)y)[(j>>3)*64+(tid>>5)*8+(j&7)]=__float2half_rn(out);
        }else if constexpr(HalfOutput)((half*)y)[loc]=__float2half_rn(out);else y[loc]=out;
    }
}
