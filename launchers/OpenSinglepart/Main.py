# -*- coding: utf-8 -*-
import clr
from System.IO import Path
clr.AddReferenceToFileAndPath(Path.Combine(Path.GetDirectoryName(__file__), 'OpenSinglepartRibbon20261120.dll'))
from OpenSinglepartRibbonV3 import Script
Script.Main()
