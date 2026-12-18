# -*- coding: utf-8 -*-
import clr
from System.IO import Path
folder = Path.GetDirectoryName(__file__)
clr.AddReferenceToFileAndPath(Path.Combine(folder, 'StudHolesRibbon.dll'))
clr.AddReferenceToFileAndPath(Path.Combine(folder, 'StudHolesModern20261118.dll'))
from StudHolesModern import Script
Script.Main()
