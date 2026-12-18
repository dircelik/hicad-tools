# -*- coding: utf-8 -*-
import clr
from System.Diagnostics import Stopwatch
from System.IO import Path

timer = Stopwatch.StartNew()
clr.AddReferenceToFileAndPath(Path.Combine(Path.GetDirectoryName(__file__), 'SelectGeometricEqualsModern20261118.dll'))
from SelectGeometricEqualsModern import Command
Command.StartupMilliseconds = timer.Elapsed.TotalMilliseconds
Command.Main()
