import numpy as np,struct
def read(f):
    b=open(f,'rb').read(); p=12; fmt=None; data=None
    while p+8<=len(b):
        i,n=b[p:p+4],struct.unpack('<I',b[p+4:p+8])[0]
        if i==b'fmt ': fmt=struct.unpack('<HHIIHH',b[p+8:p+24])
        if i==b'data': data=b[p+8:p+8+n]
        p+=8+n+(n&1)
    _,ch,sr,_,_,bits=fmt
    if bits==24:
        a=np.frombuffer(data[:len(data)//3*3],np.uint8).reshape(-1,3).astype(np.int32); x=((a[:,0]<<8)|(a[:,1]<<16)|(a[:,2]<<24))/2**31
    elif bits==16: x=np.frombuffer(data,'<i2')/32768
    else: x=np.frombuffer(data,'<i4')/2**31 if fmt[0]!=3 else np.frombuffer(data,'<f4').astype(float)
    return sr,x[:len(x)//ch*ch].reshape(-1,ch),bits
