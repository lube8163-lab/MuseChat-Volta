// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Route from tokens that were actually committed. No peek at benchmark IDs,
// no prompt parsing, no user or system data outside the current generation.
if(getenv("MUSE_ROUTE") && getenv("MUSE_JA") && *muse_answer_phase()){
    static const unsigned char jp[]={
#include "scriptbits.inc"
    };
    const auto& v=muse_reuse().v;
    int n=0,c=0;
    for(auto i=v.rbegin();i!=v.rend() && n<28;++i){
        if(*i==200023 || *i==200007)break;
        if(*i>=0 && *i<202048) c+=((jp[*i>>3]>>(*i&7))&1);
        ++n;
    }
    bool before=*muse_general_head();
    if(n>=18 && c<=1)*muse_general_head()=true;
    if(c>=5)*muse_general_head()=false;
    if(before!=*muse_general_head() && getenv("MUSE_DIAG"))fprintf(stderr,"FAST_ROUTE %d %d\n",dp.pos0,(int)*muse_general_head());
}
