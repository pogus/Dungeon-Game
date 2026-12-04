"""B5b-1f west inlet pillar 1: eroded column flaring into a scree/root foot (ER-49). Run:
blender -b --factory-startup --python InletPillar_1.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grove_pieces as P
P.build_pillar("1", 131, os.path.join(os.path.dirname(os.path.abspath(__file__)), "InletPillar_1.fbx"))
