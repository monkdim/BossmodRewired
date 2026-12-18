"""Refresh the private report on demand. No push, token storage or player lookup."""
from pathlib import Path
import argparse
import subprocess
import build
import traffic

def refresh(root,offline,history=None,data=None):
    root.mkdir(parents=True,exist_ok=True)
    history=history or root/'history'
    data=data or root/'private'
    data.mkdir(exist_ok=True)
    history.mkdir(exist_ok=True)
    if not offline:
        for name,repo,branch in zip(build.labels,build.repos,['main','main','master']):
            clone=history/(name.lower()+'.git')
            if not clone.exists():
                subprocess.run(['git','clone','--bare','--filter=blob:none','--single-branch','--branch',branch,
                                'https://github.com/'+repo+'.git',str(clone)],check=True)
            else:
                subprocess.run(['git','-C',str(clone),'fetch','--no-tags','origin',f'refs/heads/{branch}:refs/heads/{branch}'],check=True)
        traffic.collect(data)
    build.build(history,data,root,offline=offline)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('folder',type=Path)
    parser.add_argument('--offline',action='store_true')
    parser.add_argument('--history',type=Path)
    parser.add_argument('--data',type=Path)
    args=parser.parse_args()
    refresh(args.folder.resolve(),args.offline,args.history,args.data)
