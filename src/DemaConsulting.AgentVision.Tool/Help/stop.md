---
title: Stopping the daemon
summary: Stop the background daemon and close its cameras.
aliases:
  - shutdown
  - quit
tags:
  - tutorial
order: 7
see-also:
  - daemon
  - start
  - status
examples:
  - name: stop
    kind: command
    language: shell
    description: Stop the daemon. Exits 0, also when none runs.
    content: '{{tool}} stop'
    expect: 'not running'
---
`{{tool}} stop` asks the daemon to close all of its cameras and end, and
waits until it has ended. The command that [[#stop]] prints is the whole
command. On success it prints `AgentVision daemon stopped.`

**Safe to repeat.** With no daemon, the command says
`The AgentVision daemon is not running.` and exits 0, because the state
you asked for is reached. This makes it safe at the end of every script.
It stops only the daemon of the instance in use (`AGENTVISION_INSTANCE`, or `default`); see [[daemon]].

**Before an update.** A running daemon locks the program files of the
tool. Run `stop` before you update or rebuild the tool. The command also
stops a daemon of another tool version, so it is the way out of a version
mismatch.

**Failures.** If the daemon does not answer, the command prints
`Error: ...` and exits 1. If it answers but is still running after 10
seconds, that is an error, too. See [[daemon]] and [[status]].
