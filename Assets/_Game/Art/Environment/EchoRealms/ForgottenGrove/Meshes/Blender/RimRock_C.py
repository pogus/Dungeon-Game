"""B5b-1f rim escarpment piece C (replaces the stacked-block rim strata masses). Run:
blender -b --factory-startup --python RimRock_C.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grove_pieces as P
P.build_rim("C", 67, os.path.join(os.path.dirname(os.path.abspath(__file__)), "RimRock_C.fbx"))
