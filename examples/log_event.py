"""A small local example for TriggerN7's Run command and Run Python script actions."""
from datetime import datetime
import os
from pathlib import Path

log = Path(__file__).with_name("activity.txt")
file = os.getenv("TRIGGERN7_FILE")
edge = os.getenv("TRIGGERN7_EDGE")
event = Path(file).name if file else ("USB " + edge if edge else "Workflow ran")

with log.open("a", encoding="utf-8") as output:
    output.write(f"{datetime.now():%Y-%m-%d %H:%M:%S}  {event}\n")
