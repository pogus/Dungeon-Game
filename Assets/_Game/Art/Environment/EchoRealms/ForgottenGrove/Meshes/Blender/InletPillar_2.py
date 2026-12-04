"""B5b-1f west inlet pillar 2: eroded column flaring into a scree/root foot (ER-49). Run:
blender -b --factory-startup --python InletPillar_2.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grove_pieces as P
P.build_pillar("2", 231, os.path.join(os.path.dirname(os.path.abspath(__file__)), "InletPillar_2.fbx"))
