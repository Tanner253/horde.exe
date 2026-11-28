"""Converts Poly Haven texture sets from the Zona project (CC0) into Unity-ready PNGs.

    python -I textures.py <outDir> <set> [<set> ...]        writes <set>_d.jpg (albedo), _n.jpg (normal, OpenGL),
                                                            _m.png (R metal, G occlusion, A smoothness)
    python -I textures.py --list <set> ...                  prints mean colour / roughness only
"""
import os
import sys

sys.path.append(r"C:\Users\perci\AppData\Local\Packages\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\LocalCache\local-packages\Python312\site-packages")
import cv2
import numpy as np

SRC = r"C:\Users\perci\source\repos\Zona\public\assets\tex"


def main():
    a = sys.argv[1:]
    listing = a[0] == "--list"
    out = None if listing else a[0]
    if out:
        os.makedirs(out, exist_ok=True)
    for name in a[1:]:
        d = cv2.imread(os.path.join(SRC, name + "_diff.webp"), cv2.IMREAD_COLOR)
        n = cv2.imread(os.path.join(SRC, name + "_nor.webp"), cv2.IMREAD_COLOR)
        m = cv2.imread(os.path.join(SRC, name + "_arm.webp"), cv2.IMREAD_COLOR)
        if d is None:
            print(name, "MISSING")
            continue
        mean = d.reshape(-1, 3).mean(0)[::-1]
        rough = m[:, :, 1].mean() / 255.0 if m is not None else -1
        print("%-28s %dx%d mean #%02X%02X%02X rough %.2f nor %s" % (name, d.shape[1], d.shape[0], int(mean[0]), int(mean[1]), int(mean[2]), rough, "yes" if n is not None else "no"))
        if listing:
            continue
        cv2.imwrite(os.path.join(out, name + "_d.jpg"), d, [cv2.IMWRITE_JPEG_QUALITY, 93])
        if n is not None:
            cv2.imwrite(os.path.join(out, name + "_n.jpg"), n, [cv2.IMWRITE_JPEG_QUALITY, 96])
        if m is not None:
            # arm: R = occlusion, G = roughness, B = metal (OpenCV order is BGR)
            ao, ro, me = m[:, :, 2], m[:, :, 1], m[:, :, 0]
            mask = np.dstack([np.zeros_like(ao), ao, me, 255 - ro])   # B, G, R, A  ->  R metal, G occlusion, A smoothness
            cv2.imwrite(os.path.join(out, name + "_m.png"), mask)


if __name__ == "__main__":
    main()
