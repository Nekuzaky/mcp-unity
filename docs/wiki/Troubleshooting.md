# Troubleshooting

## Nothing answers

1. Is the project open in Unity, and does the [window](Window.md) say *Running*? If it says *Stopped*, press **Start**.
2. Ask the server directly:

   ```bash
   curl http://127.0.0.1:8090/health
   ```

   The reply names the project. If it is not the one you expect, another Editor has that port: use the address shown in the window of this project.
3. While scripts compile and when entering Play Mode, the server stops and comes back on the same port. Wait a few seconds.
4. After changing the port, press **Connect** again so the client gets the new address.

## Messages from the server

| Message | What to do |
| --- | --- |
| *Unity is not reachable at …* | From the bridge. See *Nothing answers* above. |
| *This config belongs to another Unity project …* | Open that project, or press **Connect** in the window of this one. |
| *Access level is Read-only … was refused.* | Choose *Standard* on the Dashboard if you want the AI to change things. |
| *… needs Full access* | The tool runs code, builds or changes packages. Choose *Full access* for the session, then go back. |
| *Review mode is on: … cannot be undone* | Accept or reject what is waiting, then turn **Review AI changes** off if this step is needed. |
| *Review mode is on: stop Play Mode first.* | Stop Play Mode. |
| *… has no argument called …* | The AI misspelled an argument. The message lists the right ones and nothing was done. |
| *Missing required argument …* | As above. |
| *Batch not started. Step i of n: …* | Nothing was done. See [Batches](Batches.md). |
| *Step i of n (tool) failed, so the whole batch was undone: …* | Fix that step and send the batch again. |
| *The batch ran out of time …* | Send smaller batches. |
| *Unity did not start the request in time, so nothing was changed.* | The Editor is compiling, busy or showing a dialog. |
| *Unity is still running this request and may finish it.* | Look at the scene before calling again. |
| *Cross-origin requests are not allowed.* | A web page tried to call the server. That is refused on purpose. |
| *Missing or invalid token.* | A request through a tunnel needs the current token. Copy the URL again from the **Connect** tab. |
| *Send Content-Type: application/json.* | For your own client: set the header. |

## Messages in the Console

| Message | Meaning |
| --- | --- |
| `[RavenLink] Port 8090 is used by another program or Unity project, listening on 8091 instead.` | Normal with two projects open. Press **Connect** again in this one. |
| `[RavenLink] No free port from … to …` | Twenty ports in a row are taken. Choose another in the window. |
| `[RavenLink] Client connected: …` | A client introduced itself. |

## In the window

| You see | Meaning |
| --- | --- |
| A card says *Not detected* | The client does not seem to be installed. **Set up** on the **Connect** tab still writes its config. |
| *Points to another address* | The client's config has a `unity` server with another address. **Update** replaces it after asking. |
| *Set up, not seen yet* | The config is written and the client has not made a request. Restart it, or open the project folder in it. |
| The port, token and level are back to their defaults | The project folder was moved or renamed: see [Settings and files](Settings-and-Files.md). |

## Slow calls

Unity slows down an Editor that does not have the focus. Set **Edit → Preferences → General → Interaction Mode** to *No Throttling*.

## Still stuck

The **Activity** tab shows each call with its error, `Library/RavenLink/audit.jsonl` keeps them all, and `get_editor_state` reports the last error RavenLink ignored. Include these, with your Unity and package versions, in a [bug report](https://github.com/Nekuzaky/ravenlink/issues/new/choose).
