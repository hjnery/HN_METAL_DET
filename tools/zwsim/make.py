#!/usr/bin/env python3
"""Monta o Program.cs do simulador com um caso de tools/zwsim/casos.
   python3 make.py trelica130   (padrão)  ->  dotnet run  ->  SVGs em out/"""
import sys, os
here = os.path.dirname(os.path.abspath(__file__))
caso = sys.argv[1] if len(sys.argv) > 1 else 'trelica130'
base = open(os.path.join(here, 'base.cs.txt'), encoding='utf-8').read()
cs = open(os.path.join(here, 'casos', caso + '.cs.txt'), encoding='utf-8').read()
open(os.path.join(here, 'Program.cs'), 'w', encoding='utf-8').write(base + cs)
print('Program.cs com o caso', caso)
