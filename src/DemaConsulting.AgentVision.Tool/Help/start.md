---
title: Starting the daemon
summary: Start the background daemon that keeps cameras open.
aliases:
  - launch
tags:
  - tutorial
order: 6
see-also:
  - daemon
  - stop
  - status
examples:
  - name: start
    kind: snippet
    language: shell
    save-as: start.sh
    description: Start the daemon. It returns when the daemon answers.
    content: '{{tool}} start'
  - name: twice
    kind: snippet
    language: shell
    save-as: start-twice.sh
    description: Starting again is safe and reports the daemon that runs.
    content: |
      {{tool}} start
      {{tool}} start
  - name: bad-option
    kind: command
    language: shell
    description: The command takes no options of the snap command. Exits 1.
    content: '{{tool}} start --output frame.png'
    exit: 1
    expect: 'only with'
---
`{{tool}} start` starts the background daemon of your account, as the
command that [[#start]] prints shows, and waits until the daemon answers,
usually within a second or two. On success it prints
`AgentVision daemon started (process 1234).` and exits 0. See [[daemon]]
for what the daemon does.

**Safe to repeat.** When a daemon already runs, the command only reports
it and exits 0, so a script can call it before every use, as the commands
that [[#twice]] prints do. Two `start` commands at once are safe too.

**Detached.** The daemon does not keep your console busy. The command
returns, also when a program reads its output until the end, and the
daemon goes on after you close the terminal. It has no window and prints
nothing.

**Failures.** The command prints `Error: ...` and exits 1 when the
daemon cannot be started, ends early, or does not answer within 30
seconds. The message ends with the last lines of `daemon.log`. A daemon of
another tool version is reported with the advice to run [[stop]] and then
`start` again.

The command takes no options; the command that [[#bad-option]] prints
shows the error. The daemon is per user. Agents that share a machine
each set the environment variable `AGENTVISION_INSTANCE` to their own
name before `start`, and `status` shows which instance is in use; see
[[daemon]].
