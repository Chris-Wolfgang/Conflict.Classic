type: fix

Saving the event log keeps the download's blob URL alive for a minute, so a browser that starts the download late still gets the file.
