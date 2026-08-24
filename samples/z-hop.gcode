; Z-hop should not create a printable layer
G90
M83
G1 X0 Y0 Z0.20 E1 F1800
G1 E-0.8 F2400
G1 Z0.40 F1200
G0 X10 Y0 F9000
G1 Z0.20 F1200
G1 E0.8 F2400
G1 X20 Y0 E1 F1800
; real next layer begins when printing at new Z
G1 Z0.40 F1200
G1 X30 Y0 E1 F1800
