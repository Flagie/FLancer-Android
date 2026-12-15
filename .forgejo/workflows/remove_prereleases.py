import requests
import json
import argparse

parser = argparse.ArgumentParser()
parser.add_argument("-t", "--token", action="store", dest="token", help="A valid Forgejo token.", required=True)
parser.add_argument(
    "-u",
    "--uri",
    action="store",
    dest="uri",
    help='A repository uri, i.e. "librewolf/source". Leading and trailing slashes are omitted. ',
    required=True,
)

args = parser.parse_args()


_FORGEJO_URL = "https://codeberg.org/api/v1"
_AUTH_HEADER = {"Authorization": f"Bearer {args.token}"}
_REPO_URI = args.uri

def delete_prereleases(repo_uri: str, auth_header: dict) -> requests.Response | list[requests.Response]:
    if len(repo_uri) == 0 or len(auth_header) == 0:
        raise ValueError("delete_prereleases called without valid parameters")

    get_response = requests.get(f"{_FORGEJO_URL}/repos/{repo_uri}/releases?pre-release=true")
    print(f"Removing prereleases from {repo_uri}")
    if get_response.status_code != 200:
        print(f"Unable to fetch resource with response {get_response.status_code}")
        return get_response
    else:
        del_response_list = []
        for release in json.loads(get_response.content):
            release_id = release.get("id")
            name = release.get("name", "unk")
            if not release.get("prerelease", False):
                print(f"Skipping non-prerelease: {name}")
                continue

            print(f"Deleting release {name}")
            delete_url = f"{_FORGEJO_URL}/repos/{repo_uri}/releases/{release_id}"
            del_response = requests.delete(delete_url, headers=auth_header)
            del_response_list.append(del_response)

            if del_response.status_code == 204:
                print(f"Release {name} deleted with response {del_response.status_code}")
            else:
                body = json.loads(del_response.content)
                reason = body.get("message", "") + "\n".join(body.get("errors", []))
                print(f"Failed to delete release '{name}'. Reason: {reason}")
    return del_response_list

delete_prereleases(_REPO_URI, _AUTH_HEADER)