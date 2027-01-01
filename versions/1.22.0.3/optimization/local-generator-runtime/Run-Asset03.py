import pathlib,runpy,sys
if len(sys.argv)<3: raise SystemExit('Expected dependencies directory, owned generator script and arguments')
deps,script=sys.argv[1:3]
sys.path[:0]=[str(pathlib.Path(deps).resolve()),str(pathlib.Path(script).resolve().parent)]
sys.argv=[script]+sys.argv[3:]
runpy.run_path(script,run_name='__main__')
