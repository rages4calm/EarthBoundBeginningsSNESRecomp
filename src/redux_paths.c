/* Redux only: its remembered ROM path is in rom-redux.cfg, so the two editions can stand in one folder. CMakeLists.txt
 * has the toolkit's launcher_cache.c, the one file that names rom.cfg, ask here. */
#include "host_paths.h"

#include <string.h>

int ReduxFilePath(const char *leaf, char *out, size_t max_len);

int ReduxFilePath(const char *leaf, char *out, size_t max_len)
{
    return snesrecomp_exe_dir_path(strcmp(leaf, "rom.cfg") ? leaf : "rom-redux.cfg", out, max_len);
}
