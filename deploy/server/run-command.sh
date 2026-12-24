#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Runs one command of an app inside its transient unit (<app>-owner, command_of_release). systemd counts a service ended by
# SIGTERM, SIGINT or SIGHUP as a success, so systemd-run would answer 0 for a command that never finished, and a script could open
# a door on it. This shell stands between: it ends with a failure when the unit is told to stop. The units are of Type=oneshot, where
# a signal is a failure too, so a stop that comes before the trap below is set does not count as a success either.
#
# Usage: run-command.sh <program> [<argument>...]

trap 'exit 143' HUP INT TERM
"$@"
