using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.Win32;

namespace TeraTermConnect;

internal class MainViewModel : ObservableObject
{
  public MainViewModel()
  {
    InitializeSettings();
    SetCommands();
  }

  private void InitializeSettings()
  {
    Directory.CreateDirectory(_dataFolderPath);

    if (File.Exists(_settingsFilePath))
      _teraTermPath = File.ReadAllText(_settingsFilePath);
    else
      File.WriteAllText(_settingsFilePath, _teraTermPath);
  }

  private string _teraTermPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "teraterm5", "ttermpro.exe");
  private string _dataFolderPath = Path.Combine(AppContext.BaseDirectory, "data");
  private string _settingsFilePath = Path.Combine(AppContext.BaseDirectory, "settings.txt");

  private int _portNumber = 22;
  public int PortNumber
  {
    get => _portNumber;
    set => SetProperty(ref _portNumber, Math.Clamp(value, 0, 65535));
  }

  private string _id = "";
  public string Id
  {
    get => _id;
    set
    {
      SetProperty(ref _id, value);
      GenerateCommand?.RaiseCanExecuteChanged();
    }
  }

  private string _password = "";
  public string Password
  {
    get => _password;
    set
    {
      SetProperty(ref _password, value);
      GenerateCommand?.RaiseCanExecuteChanged();
    }
  }

  private string _clientIp = "";
  public string ClientIp
  {
    get => _clientIp;
    set
    {
      SetProperty(ref _clientIp, value);
      GenerateCommand?.RaiseCanExecuteChanged();
    }
  }

  private string _clientScript = "";
  public string ClientScript
  {
    get => _clientScript;
    set => SetProperty(ref _clientScript, value);
  }

  private ScriptMode _scriptMode = ScriptMode.Config;
  public ScriptMode ScriptMode
  {
    get => _scriptMode;
    set => SetProperty(ref _scriptMode, value);
  }

  private bool _isBusy = false;
  public bool IsBusy
  {
    get => _isBusy;
    set
    {
      _isBusy = value;
      GenerateCommand?.RaiseCanExecuteChanged();
    }
  }

  public Command? GenerateCommand { get; private set; }
  public Command? OpenFileCommand { get; private set; }
  public Command<string>? ChangeScriptMode { get; private set; }

  public void SetCommands()
  {
    GenerateCommand = new(
    async () =>
    {
      if (MessageBox.Show("시작하시겠습니까?", "시작", MessageBoxButton.OKCancel) == MessageBoxResult.Cancel)
        return;

      if (Path.GetFileName(_teraTermPath) != "ttermpro.exe")
      {
        MessageBox.Show("잘못된 테라텀 실행 경로입니다.", "시작할 수 없음", MessageBoxButton.OK);
        return;
      }

      IsBusy = true;

      // 파일 경로 지정
      var folderName = "TeraTerm_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
      var tempFolder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), folderName));
      string tempFolderPath = NativeMethods.GetTempPathShort(tempFolder.FullName);
      Debug.WriteLine(tempFolderPath);
      string rootFolderPath = Path.Combine(_dataFolderPath, folderName);
      string hostFilePath = Path.Combine(tempFolderPath, "host.txt");
      string failFilePath = Path.Combine(tempFolderPath, "connection_fail.txt");
      string receiveFilePath = Path.Combine(tempFolderPath, "receive.txt");
      string logFilePath = Path.Combine(tempFolderPath, "log.txt");

      // 호스트 파일 생성
      using (var writer = File.CreateText(hostFilePath))
      {
        foreach (string ip in GetLines(ClientIp, true, true))
          writer.WriteLine(ip);
      }

      // 매크로 스크립트 작성
      StringBuilder script = new();
      if (ScriptMode == ScriptMode.Config)
        foreach (string scr in GetLines(ClientScript, false, false))
          script.AppendLine(ParseScriptToConfig(scr));
      else if (ScriptMode == ScriptMode.Macro)
        foreach (string scr in GetLines(ClientScript, false, false))
          script.AppendLine(scr);

      // 매크로 파일 생성
      string macro =
      $"""
      mtimeout = 500
      fileopen receivefhandle '{receiveFilePath}' 1
      fileopen hostfhandle '{hostFilePath}' 0

      ; 호스트 순차 연결
      while 1

      filereadln hostfhandle ip

      if result = 1 then
      break
      endif

      ;연결 문자열 생성
      sprintf2 connectionStr '%s:{PortNumber} /ssh /nosecuritywarning /auth=password /user={Id} /passwd={Password}' ip
      connect connectionStr

      ; 연결 성공 시
      if result = 2 then
      logopen '{logFilePath}' 0 1
      sprintf2 logHeader #13#10'=========== Log for %s ==========='#13#10 ip
      logwrite logHeader

      sprintf2 receiveHeader #13#10'========= Reception from %s ========='#13#10 ip
      filewrite receivefhandle receiveHeader

      ; 스크립트 실행
      {script}
        
      mpause 500
      sprintf2 footer #13#10'========================================'#13#10
      logwrite footer
      logclose

      filewrite receivefhandle footer

      disconnect 0
      mpause 1000

      ; 연결 실패 시
      else
      fileopen failfhandle '{failFilePath}' 1
      filewriteln failfhandle ip
      fileclose failfhandle

      endif

      endwhile

      fileclose receivefhandle
      fileclose hostfhandle
      end

      :Sub_flush
      ; 내부 버퍼 비움
      result = 1
      while result = 1
      recvln
      endwhile

      sendln commandStr
      recvln

      prevLine = ''
      
      result = 1
      while 1

      if result != 1 then
      break
      endif

      filewriteln receivefhandle prevLine
      recvln
      prevLine = inputstr
      endwhile

      return
      """;

      string macroFilePath = Path.Combine(tempFolderPath, "macro.ttl");
      File.WriteAllText(macroFilePath, macro);

      // 프로세스 실행
      try
      {
        // 테라텀 실행
        using var teraTermProcess = Process.Start(new ProcessStartInfo()
        {
          FileName = _teraTermPath,
          Arguments = $"/M={macroFilePath}",
        }) ?? throw new ArgumentNullException();

        await teraTermProcess.WaitForExitAsync();

        // 매크로 실행 중 확인
        do
        {
          await Task.Delay(1000);
        } while (Process.GetProcessesByName("ttpmacro").Length != 0);

        Directory.Move(tempFolderPath, rootFolderPath);
        // 완료 확인창
        if (MessageBox.Show(
          $"""
          매크로 실행을 완료하여
          {rootFolderPath}에 저장하였습니다.
          
          실행 결과를 확인하시겠습니까?
          """,
          "완료", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
        {
          try
          {
            Process.Start(new ProcessStartInfo()
            {
              FileName = "explorer.exe",
              Arguments = rootFolderPath,
              UseShellExecute = true
            });
          }
          catch (Exception) { }
        }
      }
      catch (Exception)
      {
        MessageBox.Show("오류가 발생하였습니다.", "시작할 수 없음", MessageBoxButton.OK);
        return;
      }
      finally
      {
        IsBusy = false;
      }
    },
    () =>
    {
      bool result = !IsBusy && !string.IsNullOrWhiteSpace(ClientIp) && !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Password);
      return result;
    });

    OpenFileCommand = new(() =>
    {
      OpenFileDialog dialog = new()
      {
        Multiselect = false,
        DefaultDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        InitialDirectory = _teraTermPath,
        Filter = "Executable file|*.exe"
      };
      if (dialog.ShowDialog() == true)
      {
        _teraTermPath = dialog.FileName;
        File.WriteAllText(_settingsFilePath, _teraTermPath);
      }
    });

    ChangeScriptMode = new((mode) =>
    {
      ScriptMode = mode switch
      {
        "Macro" => ScriptMode.Macro,
        "Config" or _ => ScriptMode.Config
      };
    });
  }

  private List<string> GetLines(string text, bool ignoreWhiteSpace = true, bool textTrimming = true)
  {
    List<string> lines = new();

    if (textTrimming)
      text = text.Trim();

    using StringReader reader = new(text);

    string? line;
    while ((line = reader.ReadLine()) is not null)
    {
      if (ignoreWhiteSpace && string.IsNullOrWhiteSpace(line))
        continue;

      lines.Add(line);
    }

    return lines;
  }
  private string ParseScriptToConfig(string text)
  {
    var match = Regex.Match(text, @"^\s*\[(?<cmd>\S*)\]\s*(?<config>.*)$");
    try
    {
      if (match.Success)
      {
        string cmd = match.Groups["cmd"].Value.Trim().ToLower();
        string config = match.Groups["config"].Value;
        return cmd.Length switch
        {
          0 => config,
          1 => cmd switch
          {
            "#" => "",                      // comment
            "m" => config,                  // macro
            "s" => $"sendln '{config}'",    // send
            "w" => $"wait '{config}'",      // wait
            "p" when int.TryParse(config, out int sec) => $"mpause {sec}",
            "r" =>
            $"""
            commandStr = '{config}'
            call Sub_flush
            """,
            _ => config
          },
          _ => $"{cmd} '{config}'"
        };
      }
    }
    catch (Exception) { }
    return $"sendln '{text}'";
  }
}

internal enum ScriptMode { Config, Macro }