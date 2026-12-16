"""Reconcile ControlAcceptance log balances. No game process or game API is used."""

from collections import Counter
from pathlib import Path
import re
import sys


def reconcile(source: Path, route: str) -> None:
    balance = 100
    days = served = gross = purchases = household = operating = 0
    active = settled = passed = False
    recipes = Counter()
    print("day,opening,household,receipts,purchases,operating,closing,served,dread")

    def check(condition, problem):
        if not condition:
            raise ValueError(f"{source}:{number} {problem} during {line}")

    for number, raw in enumerate(source.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
        if not raw.startswith("[Controls] "):
            continue
        line = raw[len("[Controls] "):]
        if line.startswith("FAIL"):
            raise ValueError(f"Runner failed at {source}:{number}")
        if line.startswith("Begin "):
            check(line.startswith(f"Begin {route} "), "Wrong route")
        elif line.startswith("Started at"):
            check(line == "Started at 100", "Opening cash")
        elif match := re.match(r"Day (\d+) balance (\d+) alley", line):
            check(not active and int(match[1]) == days + 1, "Day sequence")
            active = True
            days += 1
            opening = balance
            start = served
            groceries = min(40, balance) if days in (3, 6) else 0
            household += groceries
            balance -= groceries
            check(int(match[2]) == balance, "Household deduction")
            income = costs = 0
        elif match := re.fullmatch(r"Bought (.+) for (\d+)", line):
            check(active, "Purchase outside shift")
            price = int(match[2])
            check(0 < price <= balance, "Unaffordable purchase")
            balance -= price
            purchases += price
            costs += price
        elif match := re.match(r"Paid (.+) \+(\d+) balance (\d+) remaining", line):
            check(active and route == "paid", "Unexpected sale")
            value = int(match[2])
            balance += value
            gross += value
            income += value
            served += 1
            recipes[match[1]] += 1
            check(int(match[3]) == balance, "Receipt")
        elif match := re.match(r"Closed day (\d+) balance (\d+) served (\d+) dread (\d+)", line):
            check(active and days == int(match[1]), "Closing sequence")
            active = False
            charge = min(18, balance)
            balance -= charge
            operating += charge
            check(int(match[2]) == balance and int(match[3]) == served, "Closing totals")
            print(days, opening, groceries, income, costs, charge, balance,
                  served-start, match[4], sep=",")
        elif match := re.fullmatch(r"Outcome (True|False) remaining (\d+)", line):
            check(not active and days == 7 and not settled, "Settlement day")
            paid = route == "paid"
            check((balance >= 3000) == paid == (match[1] == "True"), "Debt eligibility")
            check(int(match[2]) == balance - (3000 if paid else 0), "Settlement amount")
            settled = True
        elif line == f"PASS {route} then restart":
            check(settled, "Restart before settlement")
            passed = True
    if not passed:
        raise ValueError("No final restart confirmation")
    print(f"Reconciled {route} with {served} orders, {gross} receipts, {purchases} purchases,"
          f" {household} household, {operating} operating, {balance} before debt.", file=sys.stderr)
    print(dict(recipes), file=sys.stderr)


if __name__ == "__main__":
    if len(sys.argv) != 3 or sys.argv[2] not in ("paid", "unpaid"):
        sys.exit("Usage: python Tools/check_campaign.py input.log paid|unpaid")
    reconcile(Path(sys.argv[1]), sys.argv[2])
