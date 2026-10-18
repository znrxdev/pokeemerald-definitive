#ifndef GUARD_TASK_H
#define GUARD_TASK_H

#define HEAD_SENTINEL 0xFE
#define TAIL_SENTINEL 0xFF
#define TASK_NONE TAIL_SENTINEL

#define NUM_TASKS 16
#ifdef PORTABLE
#define NUM_TASK_DATA 32
#else
#define NUM_TASK_DATA 16
#endif

typedef void (*TaskFunc)(u8 taskId);

struct Task
{
    TaskFunc func;
    bool8 isActive;
    u8 prev;
    u8 next;
    u8 priority;
#ifdef PORTABLE
    // Host pointers do not fit in the original pair of 16-bit task slots.
    ALIGNED(8) s16 data[NUM_TASK_DATA];
    TaskFunc followupFunc;
    union
    {
        void *genericPtr[2];
        uintptr_t intPtr[NUM_TASK_DATA];
        void (*funcPtr)(void);
        TaskFunc funcPtr_task;
        struct Sprite *spritePtr;
        struct Pokemon *monPtr;
    } ptr;
#else
    s16 data[NUM_TASK_DATA];
#endif
};

extern struct Task gTasks[];

void ResetTasks(void);
u8 CreateTask(TaskFunc func, u8 priority);
void DestroyTask(u8 taskId);
void RunTasks(void);
void TaskDummy(u8 taskId);
void SetTaskFuncWithFollowupFunc(u8 taskId, TaskFunc func, TaskFunc followupFunc);
void SwitchTaskToFollowupFunc(u8 taskId);
bool8 FuncIsActiveTask(TaskFunc func);
u8 FindTaskIdByFunc(TaskFunc func);
#ifdef PORTABLE
void SetWordTaskArg(u8 taskId, u8 dataElem, uintptr_t value);
uintptr_t GetWordTaskArg(u8 taskId, u8 dataElem);
#else
void SetWordTaskArg(u8 taskId, u8 dataElem, u32 value);
u32 GetWordTaskArg(u8 taskId, u8 dataElem);
#endif

#endif // GUARD_TASK_H
