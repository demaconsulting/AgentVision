---
title: Closing cameras in the daemon
summary: Close one camera, or every camera, that the daemon holds open.
aliases:
  - release
tags:
  - tutorial
order: 10
see-also:
  - daemon
  - open
  - status
examples:
  - name: close
    kind: snippet
    language: shell
    save-as: close.sh
    description: Close camera 1 in the running daemon. Needs a camera.
    content: '{{tool}} close --camera 1'
  - name: close-all
    kind: command
    language: shell
    description: Close every camera. Exits 0, also when none is open.
    content: '{{tool}} close --all'
    expect: 'no camera'
  - name: no-daemon
    kind: command
    language: shell
    description: Closing one camera needs a running daemon. Exits 1.
    content: '{{tool}} close --camera 0'
    exit: 1
    expect: 'not running'
  - name: neither
    kind: command
    language: shell
    description: The command needs a camera or --all. Exits 1.
    content: '{{tool}} close'
    exit: 1
    expect: 'requires --camera'
---
`{{tool}} close` closes cameras that the daemon holds open, which frees them for
other programs. The daemon itself keeps running.

```shell
{{tool}} close --camera 1
{{tool}} close --all
```

## Options

Give one of these, never both:

- --camera CAMERA: Close this camera: its index, `Id`, or name.
- --all: Close every open camera.

## One camera

`{{tool}} close --camera 1` closes camera 1 and prints `Closed camera 1: NAME`
([[#close]]). The camera must be open. If it is not, or the daemon does not
run, the command prints `Error: ...` and exits 1 ([[#no-daemon]]). Status shows
which cameras are open (more in [[status]]).

## All cameras

`{{tool}} close --all` is safe to repeat: with nothing open, or with no daemon,
it says so and exits 0 ([[#close-all]]). Use it to free every camera without
stopping the daemon. To end the daemon as well, use stop (more in [[stop]]).

## Missing option

Without --camera or --all the command exits 1 ([[#neither]]). A closed camera
opens again with the next snap or with open (more in [[open]] and [[daemon]]).
