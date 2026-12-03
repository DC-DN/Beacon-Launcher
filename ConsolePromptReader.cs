using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

static class ConsolePromptReader
{
    // ZombieBuddy writes its y/n questions without a newline. BeginOutputReadLine
    // alone leaves those questions invisible while Java waits for an answer.
    internal static async Task Read(StreamReader reader,Action<string> emit)
    {
        var pending=new StringBuilder();
        var buffer=new char[2048];
        try {
            int count;
            while((count=await reader.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0) {
                for(int i=0;i<count;i++) {
                    char ch=buffer[i];
                    if(ch=='\n') { if(pending.Length>0) emit(pending.ToString().TrimEnd('\r')); pending.Clear(); }
                    else pending.Append(ch);
                    if(ch==' ' && pending.Length>=7 && pending[pending.Length-2]==':' && pending.ToString().EndsWith("[y/n]: ",StringComparison.Ordinal)) {
                        emit(pending.ToString()); pending.Clear();
                    }
                }
                if(pending.Length>65536) { emit(pending.ToString()); pending.Clear(); }
            }
            if(pending.Length>0) emit(pending.ToString());
        } catch(ObjectDisposedException) { }
          catch(IOException) { }
    }
}

