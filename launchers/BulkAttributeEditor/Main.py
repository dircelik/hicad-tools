# -*- coding: utf-8 -*-
import clr
from System.IO import Path
clr.AddReferenceToFileAndPath(Path.Combine(Path.GetDirectoryName(__file__), 'BulkAttributeEditorRibbonR4.dll'))
from BulkAttributeEditorRibbonR4 import Script
Script.Main()
