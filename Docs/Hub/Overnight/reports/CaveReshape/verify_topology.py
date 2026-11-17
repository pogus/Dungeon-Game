from pathlib import Path
from collections import defaultdict
import numpy as np

def read(path):
 v=[];t=[]
 for l in open(path):
  a=l.split()
  if a[0]=='v': v.append(list(map(float,a[1:])))
  elif a[0]=='f':t.append([int(x)-1 for x in a[1:]])
 return np.array(v),np.array(t)
v,t=read('Temp/CaveOriginal.obj');w,u=read('Temp/CaveReshaped.obj')
ids=np.array(list(range(7,23))+[6649,6650,6736,6737]+list(range(8828,9074)))
old=v[t[ids]];new=w[u[9034:]]
print('Exterior triangles exact:',np.array_equal(t[np.setdiff1d(np.arange(len(t)),ids)],u[:9034]))
print('Original vertex positions exact:',np.array_equal(v,w[:len(v)]))
print('Degenerate new triangles:',np.sum(np.linalg.norm(np.cross(new[:,1]-new[:,0],new[:,2]-new[:,0]),axis=1)<1e-7))
oldn=np.cross(old[:,1]-old[:,0],old[:,2]-old[:,0]);newn=np.cross(new[:,1]-new[:,0],new[:,2]-new[:,0]);print('Flipped relative to parent face:',np.sum((np.repeat(oldn,64,axis=0)*newn).sum(1)<0))
def boundaries(tris):
 d=defaultdict(list)
 for tri in tris:
  for a,b in zip(tri,np.roll(tri,-1,axis=0)):
   ka=tuple(np.round(a,4));kb=tuple(np.round(b,4));d[tuple(sorted([ka,kb]))].append((a,b))
 return [x[0] for x in d.values() if len(x)==1],sum(len(x)>2 for x in d.values())
bd,non=boundaries(old);nb,nn=boundaries(new)
print('Original boundary edges:',len(bd),'new:',len(nb),'expected:',len(bd)*8,'nonmanifold:',nn)
# Cap each original boundary loop with its own centroid, identical for both versions.
by={tuple(np.round(a,4)):(a,b) for a,b in bd};caps=[];loops=0
while by:
 a,b=by.pop(next(iter(by)));loop=[(a,b)];start=tuple(np.round(a,4));key=tuple(np.round(b,4))
 while key!=start:
  if key not in by:raise RuntimeError('Unclosed original boundary loop')
  a,b=by.pop(key);loop.append((a,b));key=tuple(np.round(b,4))
 center=np.mean([a for a,b in loop],axis=0);caps += [[center,b,a] for a,b in loop];loops+=1
anchor=np.array([150.,60.,500.])
def volume(tris):
 q=np.asarray(tris)-anchor;return np.einsum('ij,ij->i',q[:,0],np.cross(q[:,1],q[:,2])).sum()/6
ov=abs(volume(old)+volume(caps));nv=abs(volume(new)+volume(caps))
print('Boundary loops capped for measurement:',loops)
print(f'Original capped cavity volume: {ov:.3f} m3; reshaped: {nv:.3f} m3; change: {(nv/ov-1)*100:.3f}%')
assert np.array_equal(t[np.setdiff1d(np.arange(len(t)),ids)],u[:9034]), 'Exterior topology changed'
assert np.array_equal(v,w[:len(v)]), 'Original vertices moved'
assert np.all(np.linalg.norm(newn,axis=1)>1e-7), 'Degenerate interior face'
assert np.all((np.repeat(oldn,64,axis=0)*newn).sum(1)>0), 'Folded interior face'
assert len(nb)==len(bd)*8 and nn==0, 'New crack or nonmanifold edge'
assert abs(nv/ov-1)<.02, 'Cave volume changed by over 2%'
print('PASS: all geometry assertions')
