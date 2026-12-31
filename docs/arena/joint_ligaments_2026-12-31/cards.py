import json
V={"org":"vkf","rounds":3,"break":41.96,"seconds":700,"referee":True}
ids=['haruki-miyagi','ryo-nishikawa','tsuyoshi-iwaki','ren-kazama','daichi-domon','toru-nagase','shun-nikaido','jin']
jobs=[]
def add(g,i,c,seeds):
    json.dump(c,open(f'cards/{g}{i}.json','w'))
    for a in range(1,seeds+1,4): jobs.append(f'{g}{i} {a}-{a+3}')
for i,(a,b) in enumerate(zip(ids,ids[3:]+ids[:3])):
    add('open',i,V|{"division":"open","fighters":[a,b]},16)
    add('shinken',i,V|{"division":"shinken","fighters":[a,b]},8)
for i,(a,b) in enumerate([('daichi','sean'),('edgar','konrad'),('jin','edgar'),('gaston','daichi'),('konrad','sean'),('orgud','daichi')]):
    add('vfc',i,{"org":"vfc","seconds":180,"fighters":[a,b]},8)
for i,(a,b) in enumerate([('yoandry','narong'),('marcus','yoandry')]):
    add('ivf',i,{"org":"ivf","seconds":180,"rounds":3,"fighters":[a,b]},8)
open('jobs.txt','w').write('\n'.join(jobs)+'\n'); print(len(jobs))
