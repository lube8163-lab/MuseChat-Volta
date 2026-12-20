// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Consume the gate/up result once, in the precision that down actually reads.
// Only called after checking graph use counts and the four packed tensor shapes.
bool muse_ffn8(ggml_backend_cuda_context & ctx,const ggml_tensor *g,const ggml_tensor *u,
               const ggml_tensor *x,const ggml_tensor *d,ggml_tensor *out){
    if(!fast_words()||study_mode()!=2||x->ne[0]!=6656||x->ne[1]!=8||x->ne[2]!=1||x->ne[3]!=1||
        x->type!=GGML_TYPE_F32 || out->type!=GGML_TYPE_F32||
        !ggml_are_same_shape(x,out)||!ggml_is_contiguous(x)||!ggml_is_contiguous(out))return false;
    for(const ggml_tensor *t:{g,u,d}){
        if(t->type!=GGML_TYPE_Q4_K||!ggml_cuda_q4k_skinny_is_repacked(t)||
           t->ne[0]!=(t==d?19968:6656)||t->ne[1]!=(t==d?6656:19968)||
           t->ne[2]!=1||t->ne[3]!=1||!ggml_is_contiguous(t))return false;
    }
    const half2 *aux=study_find(d->data);
    if(!aux)return false;
    ggml_cuda_pool_alloc<half> input(ctx.pool(),8*6656);
    ggml_cuda_pool_alloc<half> z(ctx.pool(),8*19968);
    auto stream=ctx.stream();
    stripe_muse<<<208,256,0,stream>>>((const float*)x->data,input.get());
    tile8<6656,8,2,true,false,2,2,true,true><<<624,512,0,stream>>>(
        (const uint8_t*)g->data,(const uint8_t*)u->data,input.get(),(float*)z.get(),19968,nullptr,nullptr);
    tile8<19968,8,2,false,true,2,2,false,true><<<208,256,0,stream>>>(
        (const uint8_t*)d->data,nullptr,z.get(),(float*)out->data,6656,aux,nullptr);
    CUDA_CHECK(cudaGetLastError());
    static bool once=false;
    if(!once){once=true;fprintf(stderr,"MUSE_FFN8 striped intermediate\n");}
    return true;
}
