// MuseChat Volta | Modified 2026-12-20 | GPL-3.0. See engine/CHANGES.md.
// Extend one root or second-word decision from the current prompt and public, same-tokenizer suffix counts.
// If the word is not already in the lattice it must be a leaf. No draft token bypasses target verification.
if(d<2){
    const auto &hist=muse_reuse().v;
    const int n=(int)hist.size();
    auto suffix=[&](int i)->int{
        if(d && !i)return int(lattice[(size_t)(beg+1)*n_embd_dec+r]);
        return i-d<n?(int)hist[n-1-(i-d)]:-1;
    };
    int candidate=-1;
    float confidence=0;
    unsigned long long phrase=0;
    for(int j=0;j<std::min(5,n+d);++j){
        const int a=suffix(j);
        if(a<0||a>=200000)break;
        phrase=(phrase*100003ull+a+1)&((1ull<<45)-1);
        if(!j)continue;
        auto hit=std::lower_bound(std::begin(phrases),std::end(phrases),phrase,
                    [](const auto &h,unsigned long long p){return h.key<p;});
        if(hit!=std::end(phrases) && hit->key==phrase && hit->d==j+1 && hit->p>235){
            candidate=hit->token;
            confidence=.001f*hit->p*std::min(1.f,.75f+.06f*j);
        }
    }
    if(dp.prompt && n+d>=2){
        const auto &src=*dp.prompt;
        const int end=std::min((int)src.size(),dp.pos0-n+1);
        int longest=1;
        for(int i=end-1;i>=std::max(2,end-512);--i)if(src[i-1]==suffix(0)){
            int k=0;
            while(k<n+d && k<i && k<8 && src[i-k-1]<200000 && src[i-k-1]==suffix(k))++k;
            if(k<=longest||src[i]<0||src[i]>=200000)continue;
            longest=k;
            const float score=std::min(.94f,.28f+.18f*(k-2));
            if(score>confidence){candidate=src[i];confidence=score;}
        }
    }
    if(candidate>=0 && candidate<200000 && confidence>0.f){
        const float mx=*std::max_element(sc,sc+16);
        int where=0;
        while(where<16 && (int)row[where]!=candidate)++where;
        if(where<16){
            sc[where]+=std::min(1.25f,confidence*1.61f);
        } else if(confidence>.34f){
            const int last=(int)(std::min_element(sc,sc+16)-sc);
            o.extra=last;o.word=candidate;
            sc[last]=mx-std::max(.36f,2.9f-2.64f*confidence);
        }
    }
}
