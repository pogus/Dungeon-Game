"""B5b-1f overlook gallery parapet: weathered coping with broken edges and chipped ends. Run:
blender -b --factory-startup --python OverlookParapet.py"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import grove_pieces as P
P.build_parapet(77, os.path.join(os.path.dirname(os.path.abspath(__file__)), "OverlookParapet.fbx"))
