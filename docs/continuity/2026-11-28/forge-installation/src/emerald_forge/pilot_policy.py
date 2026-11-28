"""Candidate-only installation-relative output authority; environment cannot widen it.
Original 067 policy is preserved in the baseline; never install over it implicitly.
"""
from pathlib import Path
AUTHORIZED_ROOT = Path(__file__).resolve().parents[3] / "forge-output"
