; parser should report/ignore malformed input according to policy without crashing
G90
M83
G1 X10 Y10 Z0.2 E1 F1800
G1 Xnot-a-number Y20
THIS IS NOT GCODE
G999 X1 Y2
G1 E-0.8 F2400
G0 X20 Y20 F9000
G1 E0.8 F2400
