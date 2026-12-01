import json
import os
import sys
import time

repo_path = sys.argv[1]
version = sys.argv[2]
repo_full_name = sys.argv[3]
channel = sys.argv[4] if len(sys.argv) > 4 else 'latest'

json_path = os.path.join(repo_path, 'pluginmaster.json')

with open(json_path, 'r', encoding='utf-8') as f:
    data = json.load(f)

entry = data[0] if data else {}

tag = f"v{version}-testing" if channel == 'testing' else f"v{version}"
download_url = f"https://github.com/{repo_full_name}/releases/download/{tag}/latest.zip"

if channel == 'testing':
    # Testing builds only move the testing channel; stable fields stay untouched.
    entry['TestingAssemblyVersion'] = version
    entry['DownloadLinkTesting'] = download_url
    entry['TestingDalamudApiLevel'] = 15
else:
    entry['Name'] = 'Questionable'
    entry['Author'] = 'liza, qstxiv, & various contributors & QianChang'
    entry['Punchline'] = '一个小小的任务助手插件。'
    entry['Description'] = '一个小小的任务助手插件，能在可能的情况下自动为你完成任务。自动寻路到任务目标，沿途完成对话与交互，并支持副本、任务战斗与蛮族日常。\n\n并非所有任务都受支持，请查看 GitHub 仓库或游戏内 /qst journal 获取最新列表。\n\n所需插件：vnavmesh、MappingTheRealm、TextAdvance'
    entry['InternalName'] = 'Questionable'
    entry['AssemblyVersion'] = version
    entry['TestingAssemblyVersion'] = version
    entry['DalamudApiLevel'] = 15
    entry['TestingDalamudApiLevel'] = 15
    entry['DownloadLinkInstall'] = download_url
    entry['DownloadLinkUpdate'] = download_url
    entry['DownloadLinkTesting'] = download_url
    entry['RepoUrl'] = f'https://github.com/{repo_full_name}'
    entry['IconUrl'] = download_url
    entry['Tags'] = ['quests', 'msq']
    entry['ApplicableVersion'] = 'any'
    entry['LoadPriority'] = 0
    entry['AcceptsFeedback'] = True
    entry['LastUpdate'] = int(time.time())

if not data:
    data = [entry]
else:
    data[0] = entry

with open(json_path, 'w', encoding='utf-8') as f:
    json.dump(data, f, indent=4, ensure_ascii=False)
