// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// A completion from the public corpus may be added even when marginal top-16
// missed it. Only a verified leaf can come from this path.
const float * unary=v.row+16+16*v.prev;
float local[16];
for(int l=0;l<16;l++){local[l]=unary[l];v.ids[l]=(int)v.row[l];}
if(words){
    const int anchor=j?result[j-1]:dp.id_last;
    const auto a=std::lower_bound(std::begin(lex),std::end(lex),anchor,[](const auto & row,int x){return row.prev<x;});
    int ex=-1; float exval=-1;
    for(auto z=a;z!=std::end(lex) && z->prev==anchor;++z){
        const int slot=(int)(std::find(v.ids,v.ids+16,z->word)-v.ids);
        if(slot!=16)local[slot]+=z->value*(j?.62f:.80f);
        else if(z->value>exval){exval=z->value;ex=z->word;}
    }
    if(exval>1.4f) {
        float mx=*std::max_element(local,local+16);
        const int r=(int)(std::min_element(local,local+16)-local);
        const float v0=mx+std::min(-.40f,1.1f*std::log(exval)-3.45f+exval*.8f);
        if(v0>local[r]){local[r]=v0;v.ids[r]=ex;v.extra=r;}
    }
}
const float *s=local;
