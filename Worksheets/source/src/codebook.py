from __future__ import annotations

from typing import List


def rotate_nibbles(code: int, shift: int) -> int:
    """Circularly rotate the four 4-bit corner nibbles of a 16-bit code."""
    shift %= 4
    nibbles = [(code >> (4 * i)) & 0xF for i in range(4)]
    rotated = nibbles[shift:] + nibbles[:shift]
    out = 0
    for i, nib in enumerate(rotated):
        out |= nib << (4 * i)
    return out


def hamming_distance(a: int, b: int) -> int:
    """Compute bit-level Hamming distance between two integers."""
    return (a ^ b).bit_count()


def is_rotationally_asymmetric(code: int) -> bool:
    """Verify all 4 corner rotations produce distinct codes and >= 3 distinct nibbles."""
    rotations = {rotate_nibbles(code, s) for s in range(4)}
    if len(rotations) < 4:
        return False
    nibbles = [(code >> (4 * i)) & 0xF for i in range(4)]
    return len(set(nibbles)) >= 3


def generate_codebook(count: int, min_hamming: int = 5) -> List[int]:
    """
    Deterministically allocate `count` 16-bit codes (4 bits per corner) with:
      1. Rotational asymmetry under 90/180/270 degree turns.
      2. Hamming distance >= `min_hamming` across every pair and every rotation.
    """
    if count < 0:
        raise ValueError("count must be non-negative.")
    if min_hamming < 1:
        raise ValueError("min_hamming must be >= 1.")
    if count == 0:
        return []

    selected: List[int] = []
    candidate = 0x1A5E
    step = 0x2B73
    attempts = 0
    while len(selected) < count and attempts < 65536:
        attempts += 1
        candidate = (candidate + step) & 0xFFFF
        if not is_rotationally_asymmetric(candidate):
            continue
        ok = True
        for prev in selected:
            for shift in range(4):
                if hamming_distance(candidate, rotate_nibbles(prev, shift)) < min_hamming:
                    ok = False
                    break
            if not ok:
                break
        if ok:
            selected.append(candidate)

    if len(selected) < count:
        raise RuntimeError(f"Could not allocate {count} codes with Hamming >= {min_hamming}.")
    return selected
