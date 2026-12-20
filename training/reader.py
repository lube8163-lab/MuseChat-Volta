import os,math,struct
from pathlib import Path
def aligned(n):return ((n+31)//32)*32
class GG:
    def __init__(self,file,need_vocab=False):
        self.file=file
        with open(file,'rb') as f:
            def get(t):return struct.unpack('<'+t,f.read(struct.calcsize('<'+t)))[0]
            def string():return f.read(get('Q')).decode('utf-8')
            def val(kind):
                types='BbHhIif?xxQqd'
                if kind==8:return string()
                if kind!=9:return get(types[kind])
                t,n=get('I'),get('Q')
                if t==8:
                    if need_vocab and k=='tokenizer.ggml.tokens':return [string()for _ in range(n)]
                    for _ in range(n):f.seek(get('Q'),1)
                elif n<128:return [val(t)for _ in range(n)]
                else:f.seek(n*struct.calcsize('<'+types[t]),1)
                return []
            assert f.read(4)==b'GGUF' and get('I')==3
            self.nt=get('Q');nk=get('Q')
            self.meta={}
            for i in range(nk):
                k=string();self.meta[k]=val(get('I'))
            self.tables={}
            for i in range(self.nt):
                name=string()
                dims=tuple(get('Q') for _ in range(get('I')))
                typ,off=get('I'),get('Q')
                self.tables[name]=dims,typ,off
            self.end=f.tell()
            assert self.meta.get('general.alignment',32)==32
            self.start=aligned(self.end)
